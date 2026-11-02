"""
Снимает экраны работающего сайта и складывает их в .claude/shots/,
откуда их забирает prompts-pdf.py (раздел «Дизайн сайта»).

Запуск:  python .claude/site-shots.py [http://127.0.0.1:5099]

Сайт должен быть запущен в режиме Development на локальном адресе —
тогда работает вход «Сменить роль» (/Account/DevLogin) без пароля.

Как это работает: страница скачивается с куками нужной роли, в HTML
подставляется <base href="…">, чтобы стили и скрипты подтянулись с сайта,
и затем страница снимается headless-браузером Edge.
"""
import http.cookiejar
import io
import os
import re
import subprocess
import sys
import urllib.parse
import urllib.request

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SHOTS = os.path.join(ROOT, ".claude", "shots")
TMP = os.environ.get("TEMP", ROOT)
EDGES = [
    r"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe",
    r"C:\Program Files\Microsoft\Edge\Application\msedge.exe",
    r"C:\Program Files\Google\Chrome\Application\chrome.exe",
]

# (роль, адрес, имя файла, подпись в PDF)
PAGES = [
    ("student", "/Student/Dashboard", "01-student-dashboard", "Главная студента"),
    ("student", "/Student/Courses", "02-student-courses", "Каталог курсов"),
    ("student", "/Student/CourseDetails/1", "03-course-details", "Страница курса: программа и карта уроков"),
    ("student", "/Student/Lesson/1", "04-lesson", "Урок с видео"),
    ("student", "/Student/Tests", "05-tests", "Тесты студента"),
    ("student", "/Student/Flashcards", "06-flashcards", "Карточки для повторения"),
    ("student", "/Student/League", "07-league", "Лига и рейтинг"),
    ("student", "/Student/Achievements", "08-achievements", "Достижения"),
    ("teacher", "/Teacher/Dashboard", "09-teacher-dashboard", "Панель преподавателя"),
    ("teacher", "/Teacher/Students", "10-teacher-students", "Студенты преподавателя"),
    ("teacher", "/Teacher/Analytics", "11-teacher-analytics", "Аналитика"),
    ("teacher", "/Teacher/Courses", "12-teacher-courses", "Курсы преподавателя"),
    ("teacher", "/Teacher/Review", "13-teacher-review", "Проверка работ"),
    ("admin", "/Studio/Edit/1", "14-studio", "Студия курса: редактирование"),
    ("admin", "/Admin/Courses", "15-admin-courses", "Админ: все курсы"),
]


def login(base: str, role: str) -> urllib.request.OpenerDirector:
    """Открывает сессию нужной роли через /Account/DevLogin."""
    jar = http.cookiejar.CookieJar()
    opener = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(jar))
    page = opener.open(base + "/Account/Login", timeout=30).read().decode("utf-8", "replace")
    m = re.search(r'name="__RequestVerificationToken"[^>]*value="([^"]+)"', page)
    if not m:
        raise RuntimeError("на странице входа нет токена — сайт запущен не в режиме Development?")
    data = urllib.parse.urlencode({"role": role, "__RequestVerificationToken": m.group(1)}).encode()
    opener.open(base + "/Account/DevLogin", data=data, timeout=30).read()
    return opener


def shot(browser: str, base: str, opener, url: str, name: str) -> str | None:
    try:
        html = opener.open(base + url, timeout=60).read().decode("utf-8", "replace")
    except OSError as e:
        print(f"  {url}: не открылась ({e})", file=sys.stderr)
        return None

    # <base> — чтобы css/js/картинки подгрузились с сайта, а не из временной папки.
    html = re.sub(r"<head([^>]*)>", f'<head\\1><base href="{base}/">', html, count=1)
    page = os.path.join(TMP, f"shot-{name}.html")
    io.open(page, "w", encoding="utf-8").write(html)

    out = os.path.join(SHOTS, name + ".png")
    subprocess.run([browser, "--headless", "--disable-gpu", "--hide-scrollbars",
                    "--window-size=1440,1250", f"--screenshot={out}",
                    "file:///" + page.replace(os.sep, "/")],
                   capture_output=True, timeout=120)
    return out if os.path.exists(out) else None


def main() -> int:
    base = (sys.argv[1] if len(sys.argv) > 1 else "http://127.0.0.1:5099").rstrip("/")
    browser = next((p for p in EDGES if os.path.exists(p)), None)
    if browser is None:
        print("не найден Edge или Chrome", file=sys.stderr)
        return 2

    os.makedirs(SHOTS, exist_ok=True)
    openers, made = {}, []
    for role, url, name, caption in PAGES:
        if role not in openers:
            try:
                openers[role] = login(base, role)
            except Exception as e:  # noqa: BLE001 — сайт может быть не запущен
                print(f"вход как {role}: {e}", file=sys.stderr)
                return 3
        if shot(browser, base, openers[role], url, name):
            made.append((name, caption))
            print(f"  ✓ {caption}")

    # Подписи для PDF.
    io.open(os.path.join(SHOTS, "captions.txt"), "w", encoding="utf-8").write(
        "\n".join(f"{n}\t{c}" for n, c in made))
    print(f"снимков: {len(made)} → {SHOTS}")
    return 0 if made else 4


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    sys.exit(main())
