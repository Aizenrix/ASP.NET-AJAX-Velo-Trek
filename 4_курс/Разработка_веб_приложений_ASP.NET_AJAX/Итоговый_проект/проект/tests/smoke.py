"""Run HTTP integration checks against a fresh SQLite database (Python 3.9+)."""
import concurrent.futures
import contextlib
import datetime
import html
import http.cookiejar
import json
import os
from pathlib import Path
import re
import socket
import sqlite3
import subprocess
import tempfile
import time
import urllib.error
import urllib.parse
import urllib.request


PROJECT = Path(__file__).resolve().parents[1]
DEMO = "VeloDemo2026"
META_TOKEN = re.compile(r'<meta name="csrf-token" content="([^"]+)"')
TOKEN_FIELD = re.compile(r'name="__RequestVerificationToken"[^>]+value="([^"]+)"')


class NoRedirect(urllib.request.HTTPRedirectHandler):
    def redirect_request(self, req, fp, code, msg, headers, new_url):
        return None


class Browser:
    def __init__(self, base):
        self.base = base
        self.cookies = urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar())
        self.http = urllib.request.build_opener(self.cookies, NoRedirect())

    def call(self, path, status=200, method="GET", body=None, bearer=None, csrf=None, form=None):
        headers = {}
        payload = None
        if body is not None:
            payload = json.dumps(body).encode()
            headers["Content-Type"] = "application/json"
        if form is not None:
            payload = urllib.parse.urlencode(form).encode()
            headers["Content-Type"] = "application/x-www-form-urlencoded"
        if bearer is not None:
            headers["Authorization"] = "Bearer " + bearer
        if csrf is not None:
            headers["X-CSRF-TOKEN"] = csrf
        req = urllib.request.Request(self.base + path, payload, headers, method=method)
        try:
            response = self.http.open(req, timeout=15)
        except urllib.error.HTTPError as error:
            response = error
        with response:
            content = response.read().decode()
            assert response.code == status, (method, path, response.code, status, content[:500])
            if "json" in response.headers.get("Content-Type", ""):
                content = json.loads(content)
            return content, response.headers

    def csrf(self, path, field=False):
        page, _ = self.call(path)
        matches = (TOKEN_FIELD if field else META_TOKEN).findall(page)
        assert matches, path
        return html.unescape(matches[-1])

    def form(self, path, fields, status=302):
        fields = dict(fields, __RequestVerificationToken=self.csrf(path, field=True))
        return self.call(path, status, "POST", form=fields)

    def signin(self, email, password=DEMO):
        self.form("/Account/Login", {"Input.Email": email, "Input.Password": password})

    def jwt(self, email, password=DEMO):
        response, _ = self.call("/api/auth/login", method="POST", body={"email": email, "password": password})
        return response

    def value(self, path, **kwargs):
        return self.call(path, **kwargs)[0]


@contextlib.contextmanager
def app(db, port, log):
    command = ["dotnet", "run", "--project", "src", "--no-build", "--no-launch-profile"]
    base = f"http://127.0.0.1:{port}"
    env = dict(os.environ, ASPNETCORE_ENVIRONMENT="Production", ASPNETCORE_URLS=base,
               Seed__Demo="true", DataDirectory=str(db.parent), ConnectionStrings__VeloTracker=f"Data Source={db};Foreign Keys=True")
    with log.open("w+", encoding="utf-8") as output:
        server = subprocess.Popen(command, cwd=PROJECT, env=env, stdout=output, stderr=subprocess.STDOUT)
        try:
            client = Browser(base)
            for _ in range(100):
                if server.poll() is not None:
                    break
                try:
                    client.call("/")
                    break
                except (urllib.error.URLError, AssertionError):
                    time.sleep(0.15)
            else:
                raise RuntimeError("The test server did not start")
            if server.poll() is not None:
                raise RuntimeError("The test server exited")
            yield base
        except Exception:
            output.seek(0)
            print(output.read()[-9000:])
            raise
        finally:
            server.terminate()
            try:
                server.wait(timeout=10)
            except subprocess.TimeoutExpired:
                server.kill()
                server.wait()


def register(browser, email, name):
    fields = {"Input.FullName": name, "Input.Email": email,
              "Input.Password": "TestPass789", "Input.ConfirmPassword": "TestPass789"}
    browser.form("/Account/Register", fields)


def test(base):
    guest = Browser(base)
    home, headers = guest.call("/")
    assert "Вдоль Яузы" in home
    assert "script-src 'self'" in headers["Content-Security-Policy"]
    assert headers["X-Frame-Options"] == "DENY"
    for path in ("/About", "/Routes", "/Routes/Details/1", "/Rides", "/Rides/Details/1", "/swagger",
                 "/swagger/swagger-ui-bundle.js", "/vendor/signalr.min.js", "/css/site.css"):
        guest.call(path)
    assert "Круг по Лосиному Острову" in guest.value("/Routes")
    filtered = guest.value("/Routes?Filter.Difficulty=Easy&Filter.MinKm=15&Filter.MaxKm=20")
    assert "Вдоль Яузы" in filtered and "Круг по Лосиному Острову" not in filtered
    doc = guest.value("/swagger/v1/swagger.json")
    assert "/api/v1/routes/{id}" in doc["paths"] and "/api/v2/routes" not in doc["paths"]
    assert doc["paths"]["/api/v1/routes/{id}"]["delete"]["description"]
    assert "/api/v2/routes" in guest.value("/swagger/v2/swagger.json")["paths"]
    guest.call("/api/v1/routes", 401)
    guest.call("/hubs/rides/negotiate?negotiateVersion=1", 401, "POST")
    guest.call("/Routes/Create", 302)
    guest.call("/web/routes/1/like", 401, "POST")

    user, rider, organizer, admin = [Browser(base) for _ in range(4)]
    user.signin("user@velo.test")
    rider.signin("rider@velo.test")
    organizer.signin("organizer@velo.test")
    admin.signin("admin@velo.test", "VeloAdmin2026")
    u = user.jwt("user@velo.test")["token"]
    r = rider.jwt("rider@velo.test")["token"]
    a = admin.jwt("admin@velo.test", "VeloAdmin2026")["token"]
    user.call("/api/v1/routes", 401)  # Cookies cannot authorize the REST API.
    guest.call("/web/routes/1/like", 401, "POST", bearer=u)
    user.call("/Account/Logout", 405)
    user.call("/web/routes/1/like", 400, "POST")

    assert user.value("/api/v1/routes", bearer=u) == []
    user.call("/api/v1/routes/1", 403, bearer=u)
    user.call("/api/v2/routes/1", 403, bearer=u)
    assert user.value("/api/v1/rides", bearer=u)[0]["id"] == 2
    user.call("/api/v1/rides/1", 404, bearer=u)
    v1 = admin.value("/api/v1/routes?difficulty=Easy&minKm=15&maxKm=20", bearer=a)
    assert [item["title"] for item in v1] == ["Вдоль Яузы"]
    v2 = admin.value("/api/v2/routes/1", bearer=a)
    assert v2["averageRating"] == 5 and v2["routeStatistics"]["ratingsCount"] == 1
    assert "averageRating" not in admin.value("/api/v1/routes/1", bearer=a)
    assert "Иван Петров" in user.value("/") and ">Выйти<" in user.value("/")

    route_input = {"title": "Проверочный маршрут", "description": "По парку", "startPoint": "Вход",
                   "endPoint": "Выход", "distanceKm": 12.35, "difficulty": "Easy", "surfaceType": "Asphalt"}
    user.call("/api/v1/routes", 400, "POST", body=dict(route_input, distanceKm=0), bearer=u)
    user.call("/api/v1/routes", 400, "POST", body=dict(route_input, difficulty=999), bearer=u)
    user.call("/api/v1/routes", 400, "POST", body=dict(route_input, trackUrl="javascript:alert(1)"), bearer=u)
    result, created = user.call("/api/v2/routes", 201, "POST", body=route_input, bearer=u)
    route = result["id"]
    assert created["Location"].endswith(f"/api/v2/routes/{route}")
    rider.call(f"/api/v1/routes/{route}", 403, "PUT", body=route_input, bearer=r)
    rider.call(f"/api/v2/routes/{route}", 403, "DELETE", bearer=r)
    user.call(f"/api/v1/routes/{route}", method="PUT", body=dict(route_input, title="Обновлённый маршрут"), bearer=u)

    new_form = {f"Input.{key[0].upper() + key[1:]}": value for key, value in route_input.items()}
    new_form["Input.IsPublished"] = "true"
    page, _ = user.form("/Routes/Create", dict(new_form, **{"Input.DistanceKm": "0"}), status=200)
    assert "validation-summary-errors" in page
    _, form_route = user.form("/Routes/Create", new_form)
    assert "/Routes/Details/" in form_route["Location"]
    saved_form_route = user.value(form_route["Location"])
    assert "Проверочный маршрут" in saved_form_route
    assert "Редактировать" in user.value("/Routes")
    assert "Редактировать" not in rider.value("/Routes")

    assert user.value("/web/routes/1/like", method="POST", csrf=user.csrf("/Routes/Details/1"))["liked"] is True
    csrf = user.csrf("/Routes/Details/1")
    assert user.value("/web/routes/1/like", method="POST", csrf=csrf)["liked"] is False
    injection = "<script>alert(1)</script>"
    comment = user.value("/web/routes/1/comments", method="POST", body={"text": injection, "rating": 3}, csrf=csrf)
    assert "&lt;script&gt;alert(1)&lt;/script&gt;" in user.value("/Routes/Details/1")
    assert admin.value("/api/v2/routes/1", bearer=a)["averageRating"] == 4
    rider.call(f"/web/comments/{comment['id']}", 403, "DELETE", csrf=rider.csrf("/Routes/Details/1"))
    user.call(f"/web/comments/{comment['id']}", 204, "DELETE", csrf=csrf)
    assert injection not in user.value("/Routes/Details/1")
    for number in range(6):
        user.call("/web/routes/1/comments", method="POST", body={"text": f"Комментарий {number}"}, csrf=csrf)
    newer = guest.value("/web/routes/1/comments")
    older = guest.value(f"/web/routes/1/comments?beforeId={newer['items'][-1]['id']}")
    assert len(newer["items"]) == 5 and newer["hasMore"] and len(older["items"]) == 2

    rider.call("/api/v1/rides/2/join", 409, "POST", bearer=r)
    assert user.value("/web/rides/1/join", method="POST", csrf=csrf)["spots"] == 6
    user.call("/api/v1/rides/1/join", 409, "POST", bearer=u)
    assert user.value("/web/rides/1/join", method="DELETE", csrf=csrf)["spots"] == 7
    organizer_box = organizer.value("/web/notifications")
    assert any("свободных мест" in item["message"] for item in organizer_box)
    user_box = user.value("/api/v1/notifications", bearer=u)
    notice = user_box[0]["id"]
    admin.call(f"/api/v1/notifications/{notice}/read", 404, "PUT", bearer=a)
    assert user.value(f"/api/v1/notifications/{notice}/read", method="PUT", bearer=u)["isRead"]

    local_start = (datetime.datetime.now(datetime.timezone(datetime.timedelta(hours=3))) +
                   datetime.timedelta(days=6)).strftime("%Y-%m-%dT%H:%M")
    ride_form = {"Input.RouteId": route, "Input.Title": "Проверка мест", "Input.Description": "Берём воду",
                 "Input.StartAt": local_start, "Input.MeetingPoint": "Вход", "Input.MaxParticipants": "2"}
    page, _ = user.form("/Rides/Create", dict(ride_form, **{"Input.StartAt": "2000-01-01T10:00"}), status=200)
    assert "Дата поездки должна быть в будущем" in page
    _, ride_headers = user.form("/Rides/Create", ride_form)
    ride_path = ride_headers["Location"]
    ride = int(ride_path.rsplit("/", 1)[1])
    assert "Organizer" in user.jwt("user@velo.test")["roles"]
    assert "Проверка мест" in user.value(ride_path)
    assert "Управлять поездкой" in user.value(ride_path)
    assert "Управлять поездкой" not in rider.value(ride_path)

    race_tokens = [u, r]
    for index in range(2):
        competitor = Browser(base)
        email = f"smoke-{index}@velo.test"
        register(competitor, email, f"Участник {index}")
        session = competitor.jwt(email, "TestPass789")
        assert session["roles"] == ["User"]
        race_tokens.append(session["token"])

    def attempt(bearer):
        try:
            Browser(base).call(f"/api/v1/rides/{ride}/join", 200, "POST", bearer=bearer)
            return True
        except AssertionError as error:
            assert error.args[0][2] == 409, error
            return False

    with concurrent.futures.ThreadPoolExecutor(max_workers=4) as pool:
        assert sum(pool.map(attempt, race_tokens)) == 2
    state = user.value(f"/api/v1/rides/{ride}", bearer=u)
    assert state["spots"] == 0 and len(state["participants"]) == 2
    ride_comment = {"text": "Где встречаемся?"}
    rider.call(f"/web/routes/{route}/comments?rideId={ride}", method="POST", body=ride_comment, csrf=rider.csrf(ride_path))
    assert "Где встречаемся?" in user.value(ride_path)
    edit_path = f"/Rides/Edit/{ride}"
    rider.call(edit_path, 403)
    _, updated = user.form(edit_path, dict(ride_form, **{"Input.Status": "Started"}))
    assert updated["Location"].endswith(ride_path)
    first = state["participants"][0]
    user.call(ride_path + "?handler=Attendance", 302, "POST", form={
        "__RequestVerificationToken": user.csrf(ride_path), "participantId": first["userId"], "attendance": "Attended"
    })
    state = user.value(f"/api/v1/rides/{ride}", bearer=u)
    assert state["participants"][0]["status"] == "Attended"
    user.call(f"/api/v2/routes/{route}", 204, "DELETE", bearer=u)
    user.call(f"/api/v2/routes/{route}", 404, bearer=u)
    user.call(f"/api/v1/rides/{ride}", 404, bearer=u)
    notice = next(item for item in user.value("/api/v1/notifications", bearer=u)
                  if item["type"] == "RideCancelled" and "Проверка мест" in item["message"])
    assert notice["rideId"] is None

    for path in ("/Admin", "/Admin/Routes", "/Admin/Comments", "/Admin/Rides", "/Admin/Users", "/Account/Profile"):
        admin.call(path)
    user.call("/Admin", 403)
    rider_id = rider.jwt("rider@velo.test")["userId"]
    admin.call(f"/Admin/Users?handler=Block&id={rider_id}", 302, "POST", form={
        "__RequestVerificationToken": admin.csrf("/Admin/Users"), "blocked": "true"
    })
    rider.call("/api/v1/routes", 401, bearer=r)
    rider.call("/web/notifications", 401)
    guest.call("/api/auth/login", 401, "POST", body={"email": "rider@velo.test", "password": DEMO})
    for _ in range(5):
        guest.call("/api/auth/login", 401, "POST", body={"email": "smoke-0@velo.test", "password": "nope123"})
    guest.call("/api/auth/login", 401, "POST", body={"email": "smoke-0@velo.test", "password": "TestPass789"})
    return len(user.value("/api/v1/routes", bearer=u)), route, ride


def main():
    with tempfile.TemporaryDirectory(prefix="velotracker-smoke-") as directory:
        with socket.socket() as sock:
            sock.bind(("127.0.0.1", 0))
            port = sock.getsockname()[1]
        db = Path(directory) / "smoke.db"
        log = Path(directory) / "server.log"
        with app(db, port, log) as base:
            with sqlite3.connect(db) as data:
                for table in ["Routes", "Rides", "Participations", "Comments", "Likes", "Notifications", "AspNetUsers", "AspNetRoles"]:
                    assert data.execute(f"SELECT count(*) FROM {table}").fetchone()[0] >= 3, table
            route_count, deleted_route, deleted_ride = test(base)
        with sqlite3.connect(db) as data:
            for table, field, key in [("Routes", "Id", deleted_route), ("Rides", "Id", deleted_ride),
                                      ("Participations", "RideId", deleted_ride), ("Comments", "RouteId", deleted_route)]:
                assert data.execute(f"SELECT count(*) FROM {table} WHERE {field} = ?", (key,)).fetchone()[0] == 0
        with app(db, port, log) as base:
            browser = Browser(base)
            token = browser.jwt("user@velo.test")["token"]
            assert len(browser.value("/api/v1/routes", bearer=token)) == route_count
    print("OK: Razor, cookies, JWT, Swagger, CSRF, XSS, moderation, persistence and concurrent writes")


if __name__ == "__main__":
    main()
