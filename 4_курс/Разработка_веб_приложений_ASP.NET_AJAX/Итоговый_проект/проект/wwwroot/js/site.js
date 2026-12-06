"use strict";

const userId = document.body.dataset.userId;
const isAdmin = document.body.dataset.admin === "true";
const token = document.querySelector('meta[name="csrf-token"]')?.content;
const rideStatusNames = { Planned: "Запланирована", Started: "В пути", Completed: "Завершена", Cancelled: "Отменена" };
const participationNames = { Confirmed: "Записан", Cancelled: "Отменил участие", Attended: "Участвовал", NoShow: "Не пришёл" };
const dateFormat = new Intl.DateTimeFormat("ru-RU", {
    timeZone: "Europe/Moscow", day: "2-digit", month: "2-digit", year: "numeric", hour: "2-digit", minute: "2-digit"
});

function textElement(tag, value, className) {
    const element = document.createElement(tag);
    element.textContent = value;
    if (className) element.className = className;
    return element;
}

function toast(message, error = false) {
    const item = textElement("p", message, error ? "toast toast-error" : "toast");
    const area = document.getElementById("toasts");
    area.append(item);
    if (area.children.length > 4) area.firstElementChild.remove();
    window.setTimeout(() => item.remove(), 5500);
}

async function request(path, method = "GET", data) {
    const headers = { Accept: "application/json" };
    if (method !== "GET") headers["X-CSRF-TOKEN"] = token;
    if (data !== undefined) headers["Content-Type"] = "application/json";
    const response = await fetch(path, {
        method, headers, cache: "no-store",
        body: data === undefined ? undefined : JSON.stringify(data)
    });
    if (response.ok) return response.status === 204 ? null : response.json();
    const problem = await response.json().catch(() => ({}));
    const message = {
        400: "Проверьте заполнение полей. Если форма давно открыта, обновите страницу.",
        401: "Чтобы продолжить, войдите в аккаунт.",
        403: "У вас нет прав на это действие.",
        404: "Эта запись больше недоступна.",
        409: "Состояние записи изменилось. Обновите страницу."
    }[response.status] || "Запрос не выполнен. Попробуйте ещё раз.";
    const detail = Object.values(problem.errors || {}).flat()[0];
    throw new Error(detail || (response.status === 409 ? problem.title || message : message));
}

async function perform(button, operation) {
    if (button.disabled) return;
    button.disabled = true;
    try {
        await operation();
    } catch (error) {
        toast(error.message, true);
    } finally {
        button.disabled = false;
    }
}

function timeElement(value) {
    const element = textElement("time", dateFormat.format(new Date(value)) + " МСК");
    element.dateTime = value;
    return element;
}

document.addEventListener("submit", event => {
    const message = event.target.dataset.confirm;
    if (message && !window.confirm(message)) event.preventDefault();
});

const likes = document.getElementById("like-button");
likes?.addEventListener("click", () => perform(likes, async () => {
    const result = await request("/web/routes/" + likes.dataset.routeId + "/like", "POST");
    likes.setAttribute("aria-pressed", String(result.liked));
    likes.querySelector("[data-like-label]").textContent = result.liked ? "♥" : "♡";
    likes.querySelector("[data-like-count]").textContent = result.likesCount;
}));

const ride = document.getElementById("ride-state");
const rideId = Number(ride?.dataset.rideId) || null;
const rideEndpoint = "/web/rides/" + rideId;
let renderedRide;
let rideRequest = 0;

function updateRide(state) {
    renderedRide = state;
    const set = (key, value) => { ride.querySelector("[data-ride-" + key + "]").textContent = value; };
    set("title", state.title);
    set("description", state.description);
    set("date", dateFormat.format(new Date(state.startAt)) + " МСК");
    set("meeting", state.meetingPoint);
    set("status", rideStatusNames[state.status]);
    set("spots", state.spots);
    set("capacity", state.maxParticipants);
    set("count", state.participants.length);
    ride.querySelector("[data-ride-empty]").hidden = state.participants.length > 0;
    const members = state.participants.map(person => {
        const item = document.createElement("li");
        item.append(textElement("span", person.fullName), textElement("small", participationNames[person.status]));
        return item;
    });
    ride.querySelector("[data-ride-participants]").replaceChildren(...members);

    const join = ride.querySelector("[data-ride-join]");
    const leave = ride.querySelector("[data-ride-leave]");
    if (join && leave) {
        const open = state.status === "Planned" && new Date(state.startAt).getTime() > Date.now();
        const joined = state.participants.some(person => person.userId === userId && person.status === "Confirmed");
        join.hidden = !open || joined;
        join.disabled = state.spots === 0;
        leave.hidden = !open || !joined;
    }
}

async function refreshRide() {
    const sequence = ++rideRequest;
    const state = await request(rideEndpoint);
    if (sequence === rideRequest) updateRide(state);
}

for (const [selector, method] of [["[data-ride-join]", "POST"], ["[data-ride-leave]", "DELETE"]]) {
    const button = ride?.querySelector(selector);
    button?.addEventListener("click", async () => {
        await perform(button, async () => {
            await request(rideEndpoint + "/join", method);
            toast(method === "POST" ? "Вы записались на поездку." : "Участие отменено.");
        });
        try { await refreshRide(); }
        catch (error) {
            if (renderedRide) updateRide(renderedRide);
            toast(error.message, true);
        }
    });
}

const discussion = document.getElementById("discussion");
const routeId = Number(discussion?.dataset.routeId);
const commentList = document.getElementById("comment-list");
const moreComments = document.getElementById("more-comments");
const commentForm = document.getElementById("comment-form");

function commentsUrl(beforeId) {
    const query = new URLSearchParams();
    if (rideId) query.set("rideId", rideId);
    if (beforeId) query.set("beforeId", beforeId);
    return "/web/routes/" + routeId + "/comments?" + query;
}

function renderComment(comment) {
    const item = document.createElement("li");
    item.dataset.commentId = comment.id;
    const heading = document.createElement("div");
    heading.className = "comment-head";
    heading.append(textElement("strong", comment.author.fullName), timeElement(comment.createdAt));
    if (comment.rating) heading.append(textElement("span", "★ " + comment.rating + "/5", "pill"));
    item.append(heading, textElement("p", comment.text, "preserve-lines"));
    if (comment.author.id === userId || isAdmin) {
        const button = textElement("button", "Удалить", "text-button danger");
        button.type = "button";
        button.dataset.deleteComment = comment.id;
        item.append(button);
    }
    return item;
}

function addComment(comment, prepend) {
    if (commentList.querySelector('[data-comment-id="' + comment.id + '"]')) return;
    const item = renderComment(comment);
    const next = prepend && [...commentList.children].find(entry => Number(entry.dataset.commentId) < comment.id);
    if (next) next.before(item);
    else commentList.append(item);
    document.getElementById("no-comments").hidden = true;
}

async function loadComments(beforeId, refresh = false) {
    const page = await request(commentsUrl(beforeId));
    for (const comment of page.items) addComment(comment, refresh);
    if (!refresh || !moreComments.dataset.beforeId) {
        moreComments.dataset.beforeId = page.items.at(-1)?.id || "";
        moreComments.hidden = !page.hasMore;
    }
}

function removeComment(id) {
    commentList.querySelector('[data-comment-id="' + id + '"]')?.remove();
    document.getElementById("no-comments").hidden = commentList.children.length > 0 || !moreComments.hidden;
}

commentForm?.addEventListener("submit", event => {
    event.preventDefault();
    perform(commentForm.querySelector("button"), async () => {
        const data = new FormData(commentForm);
        const rating = Number(data.get("rating")) || null;
        const comment = await request(commentsUrl(), "POST", { text: data.get("text"), rating });
        addComment(comment, true);
        commentForm.reset();
    });
});

commentList?.addEventListener("click", event => {
    const button = event.target.closest("[data-delete-comment]");
    if (!button || !window.confirm("Удалить комментарий?")) return;
    perform(button, async () => {
        const id = button.dataset.deleteComment;
        await request("/web/comments/" + id, "DELETE");
        removeComment(id);
    });
});

moreComments?.addEventListener("click", () => perform(moreComments, async () => {
    await loadComments(moreComments.dataset.beforeId);
}));

const notices = document.getElementById("notifications");
const noticeIndicator = document.querySelector("[data-notice-indicator]");

function renderNotice(notice) {
    const item = document.createElement("li");
    item.dataset.noticeId = notice.id;
    item.dataset.unread = String(!notice.isRead);
    const details = document.createElement("div");
    const meta = textElement("p", "", "muted");
    meta.append(timeElement(notice.createdAt));
    if (notice.rideId) {
        const link = textElement("a", "К поездке ↗");
        link.href = "/Rides/Details/" + notice.rideId;
        meta.append(link);
    }
    details.append(textElement("strong", notice.message), meta);
    item.append(details);
    if (notice.isRead) item.append(textElement("span", "Прочитано", "muted"));
    else {
        const button = textElement("button", "Прочитано", "button button-small button-outline");
        button.type = "button";
        button.dataset.readNotice = notice.id;
        item.append(button);
    }
    return item;
}

let noticesRequest = 0;
async function refreshNotices() {
    const sequence = ++noticesRequest;
    const inbox = await request("/web/notifications");
    if (sequence !== noticesRequest) return;
    if (noticeIndicator) noticeIndicator.hidden = !inbox.some(item => !item.isRead);
    if (notices) {
        notices.replaceChildren(...inbox.map(renderNotice));
        document.getElementById("no-notifications").hidden = inbox.length > 0;
    }
}

notices?.addEventListener("click", event => {
    const button = event.target.closest("[data-read-notice]");
    if (button) perform(button, async () => {
        await request("/web/notifications/" + button.dataset.readNotice + "/read", "PUT");
        await refreshNotices();
    });
});

function startLive() {
    const banner = document.getElementById("connection-banner");
    const notifyConnection = message => {
        banner.textContent = message;
        banner.hidden = !message;
    };
    const connection = new signalR.HubConnectionBuilder().withUrl("/hubs/rides").withAutomaticReconnect().build();
    const ignoreFailure = operation => operation.catch(error => console.debug(error.message));
    const sync = async () => {
        if (rideId) await ignoreFailure(connection.invoke("JoinRideGroup", rideId));
        else if (routeId) await ignoreFailure(connection.invoke("JoinRouteGroup", routeId));
        const actions = [refreshNotices()];
        if (rideId) actions.push(refreshRide());
        if (discussion) actions.push(loadComments(null, true));
        await Promise.all(actions.map(ignoreFailure));
    };

    let timer;
    function scheduleRideRefresh(event) {
        if (rideId !== event.rideId) return;
        clearTimeout(timer);
        timer = setTimeout(() => ignoreFailure(refreshRide()), 80);
    }
    for (const name of ["ParticipantJoined", "ParticipantLeft", "SpotsUpdated", "RideStatusChanged"]) {
        connection.on(name, scheduleRideRefresh);
    }
    connection.on("RideRemoved", event => {
        if (event.rideId !== rideId) return;
        const status = ride.querySelector("[data-ride-status]");
        status.textContent = "Поездка удалена";
        for (const button of ride.querySelectorAll("[data-ride-join], [data-ride-leave]")) button.hidden = true;
        toast("Поездка удалена вместе с маршрутом.");
    });
    connection.on("NewComment", event => {
        if (routeId === event.routeId && rideId === event.rideId) ignoreFailure(loadComments(null, true));
    });
    connection.on("CommentRemoved", event => {
        if (discussion) removeComment(event.commentId);
    });
    connection.on("NotificationReceived", notice => {
        if (!["ParticipantJoined", "ParticipantLeft"].includes(notice.type)) toast(notice.message);
        ignoreFailure(refreshNotices());
    });
    connection.onreconnecting(() => notifyConnection("Связь прервалась. Переподключаемся…"));
    connection.onreconnected(async () => {
        await sync();
        notifyConnection("");
    });
    connection.onclose(() => notifyConnection("Связь не восстановилась. Обновите страницу."));

    const delays = [0, 2000, 5000];
    async function start(attempt = 0) {
        try {
            await connection.start();
            await sync();
            notifyConnection("");
        } catch {
            if (attempt + 1 === delays.length) {
                notifyConnection("Не удалось подключиться к обновлениям. Обновите страницу.");
                return;
            }
            notifyConnection("Подключаем обновления…");
            window.setTimeout(() => start(attempt + 1), delays[attempt + 1]);
        }
    }
    start();
}

if (userId) {
    refreshNotices().catch(error => console.debug(error.message));
    if (typeof signalR !== "undefined") startLive();
}
