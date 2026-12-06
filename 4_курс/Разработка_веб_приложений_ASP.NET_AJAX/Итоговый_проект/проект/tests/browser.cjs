const assert = require("node:assert/strict");
const { chromium } = require("playwright");
const { spawn } = require("node:child_process");
const { mkdtemp, rm } = require("node:fs/promises");
const { tmpdir } = require("node:os");
const { join, resolve } = require("node:path");
const { createServer } = require("node:net");

const project = resolve(__dirname, "..");
const marker = "<script>window.smokeXss = true</script>";

function equalText(page, selector, text) {
    return page.locator(selector).filter({ hasText: text }).waitFor();
}

async function login(page, base, email) {
    await page.goto(base + "/Account/Login");
    await page.locator("#Input_Email").fill(email);
    await page.locator("#Input_Password").fill("VeloDemo2026");
    await page.getByRole("button", { name: "Войти", exact: true }).click({ force: true });
    await page.waitForURL(base + "/");
}

function freePort() {
    return new Promise((resolvePort, reject) => {
        const server = createServer().once("error", reject);
        server.listen(0, "127.0.0.1", () => {
            const { port } = server.address();
            server.close(error => error ? reject(error) : resolvePort(port));
        });
    });
}

async function main() {
    const base = "http://127.0.0.1:" + await freePort();
    const directory = await mkdtemp(join(tmpdir(), "velo-browser-"));
    const server = spawn("dotnet", ["run", "--project", "src", "--no-build", "--no-launch-profile"], {
        cwd: project,
        env: {
            ...process.env, ASPNETCORE_ENVIRONMENT: "Production", ASPNETCORE_URLS: base,
            Seed__Demo: "true", DataDirectory: directory, ConnectionStrings__VeloTracker: "Data Source=" + join(directory, "app.db")
        }
    });
    let logs = "";
    server.stdout.on("data", data => logs += data);
    server.stderr.on("data", data => logs += data);
    let browser;
    let mobile;
    try {
        let ready = false;
        for (let i = 0; i < 80; i++) {
            if (server.exitCode !== null) throw new Error(logs);
            if (await fetch(base).then(r => r.ok).catch(() => false)) {
                ready = true;
                break;
            }
            await new Promise(resolve => setTimeout(resolve, 200));
        }
        assert.ok(ready, "test server started");
        browser = await chromium.launch({ headless: true });
        const errors = [];
        const organizer = await browser.newPage({ viewport: { width: 1400, height: 900 } });
        const user = await browser.newPage({ viewport: { width: 1400, height: 900 } });
        mobile = await browser.newPage({ viewport: { width: 390, height: 844 }, isMobile: true });
        [organizer, user, mobile].forEach(page => {
            page.setDefaultTimeout(9000);
            page.on("pageerror", error => errors.push(error.message));
        });
        let socket;
        let sockets = 0;
        await organizer.routeWebSocket("**/hubs/rides?**", ws => {
            socket = ws;
            sockets++;
            ws.connectToServer();
        });
        await Promise.all([login(user, base, "user@velo.test"), login(organizer, base, "organizer@velo.test")]);
        await Promise.all([user.goto(base + "/Rides/Details/1"), organizer.goto(base + "/Rides/Details/1")]);
        await organizer.waitForFunction(() => window.signalR);
        assert.ok(socket, "SignalR websocket was opened");
        await user.getByRole("button", { name: "Записаться", exact: true }).click({ force: true });
        await equalText(organizer, "[data-ride-spots]", "6");
        await equalText(organizer, "[data-ride-participants]", "Иван Петров");
        await equalText(organizer, "#toasts", "свободных мест: 6");

        const beforeReconnect = sockets;
        await socket.close({ code: 1012, reason: "test restart" });
        for (let i = 0; i < 40 && sockets <= beforeReconnect; i++) await new Promise(resolve => setTimeout(resolve, 250));
        assert.ok(sockets > beforeReconnect, "SignalR reconnected");
        await organizer.locator("#connection-banner").waitFor({ state: "hidden" });
        await user.getByRole("button", { name: "Отменить участие", exact: true }).click({ force: true });
        await equalText(organizer, "[data-ride-spots]", "7");
        await organizer.locator("[data-ride-participants]").getByText("Иван Петров").waitFor({ state: "detached" });

        await Promise.all([user.goto(base + "/Routes/Details/1"), organizer.goto(base + "/Routes/Details/1")]);
        await user.locator("#like-button").click({ force: true });
        await user.locator('#like-button[aria-pressed="true"]').waitFor();
        await user.locator("#comment-text").fill(marker);
        await user.getByRole("button", { name: "Отправить", exact: true }).click({ force: true });
        await equalText(user, "#comment-list", marker);
        await equalText(organizer, "#comment-list", marker);
        assert.equal(await organizer.evaluate(() => window.smokeXss), undefined);
        user.on("dialog", dialog => dialog.accept());
        await user.locator("#comment-list li").filter({ hasText: marker }).getByRole("button", { name: "Удалить" }).click({ force: true });
        await organizer.getByText(marker, { exact: true }).waitFor({ state: "detached" });
        await organizer.goto(base + "/Notifications");
        await organizer.locator('[data-unread="true"]').first().getByRole("button", { name: "Прочитано" }).click({ force: true });
        await organizer.locator('[data-unread="false"]').first().waitFor();

        await mobile.goto(base);
        assert.ok(await mobile.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth));
        await mobile.goto(base + "/swagger");
        await mobile.getByRole("button", { name: "Authorize", exact: true }).first().waitFor();
        await mobile.getByText("/api/auth/login", { exact: true }).waitFor();
        assert.deepEqual(errors, []);
        console.log("OK: browser login, AJAX, live rides/comments/notices, reconnect, XSS, mobile layout and Swagger UI");
    } catch (error) {
        console.error(logs.slice(-6000));
        if (mobile?.url().includes("/swagger"))
            console.error(await mobile.locator("body").innerText().then(text => text.slice(0, 900)).catch(() => ""));
        throw error;
    } finally {
        await browser?.close();
        if (server.exitCode === null) {
            server.kill("SIGTERM");
            await new Promise(resolve => server.once("exit", resolve));
        }
        await rm(directory, { recursive: true, force: true });
    }
}
main().catch(error => { console.error(error); process.exitCode = 1; });
