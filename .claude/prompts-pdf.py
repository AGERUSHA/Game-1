"""
Собирает журнал работы над проектом в PDF: все промпты из .claude/prompts.log
плюс список выполненной работы из истории git.

Запуск:  python .claude/prompts-pdf.py
Результат: C:/Users/Akerk/Downloads/Game1-журнал-работы.pdf

Вёрстка — обычный HTML + CSS, печать через headless Microsoft Edge,
так что никаких дополнительных библиотек ставить не нужно.
"""
import base64
import html
import io
import os
import re
import subprocess
import sys
from datetime import datetime

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
LOG = os.path.join(ROOT, ".claude", "prompts.log")
SHOTS = os.path.join(ROOT, ".claude", "shots")
OUT_DIR = os.path.join(os.path.expanduser("~"), "Downloads")
OUT_PDF = os.path.join(OUT_DIR, "Game1-журнал-работы.pdf")
EDGES = [
    r"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe",
    r"C:\Program Files\Microsoft\Edge\Application\msedge.exe",
    r"C:\Program Files\Google\Chrome\Application\chrome.exe",
    r"C:\Program Files (x86)\Google\Chrome\Application\chrome.exe",
]

AUTHOR = "Агадинова Акерке · ИСК-241"
TITLE = "Game1 — журнал работы"
SUBTITLE = "Все запросы к Claude Code и выполненная работа"

MONTHS = ["января", "февраля", "марта", "апреля", "мая", "июня",
          "июля", "августа", "сентября", "октября", "ноября", "декабря"]

# ---------------------------------------------------------------- раскладка

# Русский текст, набранный в английской раскладке: "xnj yt cltkfyj" -> "что не сделано".
EN = "qwertyuiop[]asdfghjkl;'zxcvbnm,.`QWERTYUIOP{}ASDFGHJKL:\"ZXCVBNM<>~&?$#@^"
RU = "йцукенгшщзхъфывапролджэячсмитьбюёЙЦУКЕНГШЩЗХЪФЫВАПРОЛДЖЭЯЧСМИТЬБЮЁ?,;№\"::"
LAYOUT = {e: r for e, r in zip(EN, RU)}
HINTS = {"что", "не", "сделано", "сайт", "курс", "курсы", "мне", "как", "это", "на",
         "и", "в", "запусти", "открой", "сделай", "надо", "можно", "все", "ещё",
         "есть", "мен", "закончено", "разделе", "напиши", "давай", "так",
         "курстар", "болады", "сол", "керек", "жаса", "бер", "тест", "тесты"}


def decode_layout(text: str) -> str | None:
    """Расшифровка текста, набранного не в той раскладке (None, если это не он)."""
    decoded = "".join(LAYOUT.get(ch, ch) for ch in text)
    words = re.findall(r"[а-яёА-ЯЁ]+", decoded.lower())
    hits = sum(1 for w in words if w in HINTS)
    has_cyrillic = bool(re.search(r"[а-яёА-ЯЁ]", text))
    enough = hits >= 2 and hits >= len(words) * 0.12
    return decoded if not has_cyrillic and enough else None


# ---------------------------------------------------------------- данные

def read_prompts() -> list[tuple[datetime, str]]:
    if not os.path.exists(LOG):
        return []
    raw = io.open(LOG, encoding="utf-8", errors="replace").read()
    out = []
    for stamp, body in re.findall(r"=====\s*([\d-]+ [\d:]+)\s*=====\n(.*?)(?=\n=====|\Z)", raw, re.S):
        text = body.strip()
        # В лог попадают и служебные уведомления фона — это не запросы пользователя.
        if not text or text.startswith("<task-notification>") or "<task-id>" in text:
            continue
        try:
            when = datetime.strptime(stamp, "%Y-%m-%d %H:%M:%S")
        except ValueError:
            continue
        out.append((when, text))
    return out


def read_commits() -> list[tuple[str, str, str, str]]:
    """(дата, хеш, заголовок, тело) — коммиты текущей ветки, новые сверху."""
    try:
        raw = subprocess.run(
            ["git", "-C", ROOT, "log", "-40", "--date=short", "--pretty=%h%x1f%ad%x1f%s%x1f%b%x1e"],
            capture_output=True, text=True, encoding="utf-8", timeout=60).stdout
    except (OSError, subprocess.SubprocessError):
        return []
    out = []
    for rec in raw.split("\x1e"):
        parts = rec.strip("\n").split("\x1f")
        if len(parts) == 4:
            body = "\n".join(l for l in parts[3].splitlines() if not l.startswith("Co-Authored-By"))
            out.append((parts[1], parts[0], parts[2], body.strip()))
    return out


def read_shots() -> list[tuple[str, str]]:
    """(путь к png, подпись) — снимки сайта из .claude/shots (их делает site-shots.py)."""
    caps = {}
    capfile = os.path.join(SHOTS, "captions.txt")
    if os.path.exists(capfile):
        for line in io.open(capfile, encoding="utf-8").read().splitlines():
            name, _, caption = line.partition("	")
            if caption:
                caps[name] = caption
    out = []
    for f in sorted(os.listdir(SHOTS)) if os.path.isdir(SHOTS) else []:
        if f.lower().endswith(".png"):
            out.append((os.path.join(SHOTS, f), caps.get(os.path.splitext(f)[0], os.path.splitext(f)[0])))
    return out


def ru_date(d: datetime) -> str:
    return f"{d.day} {MONTHS[d.month - 1]} {d.year}"


# ---------------------------------------------------------------- вёрстка

CSS = """
@page { size: A4; margin: 18mm 16mm 20mm; }
* { box-sizing: border-box; }
body { margin: 0; font-family: "Segoe UI", "Inter", system-ui, sans-serif;
       font-size: 10.5pt; line-height: 1.55; color: #1f2430; -webkit-print-color-adjust: exact; }
a { color: #4338ca; }

/* ---- обложка ---- */
.cover { height: 247mm; display: flex; flex-direction: column; justify-content: center;
         page-break-after: always; text-align: left; }
.cover .mark { width: 54px; height: 54px; border-radius: 16px; margin-bottom: 26px;
               background: linear-gradient(135deg, #6366f1, #a855f7); }
.cover h1 { font-size: 30pt; line-height: 1.15; margin: 0 0 10px; letter-spacing: -0.4pt; }
.cover p.sub { font-size: 12pt; color: #5b6478; margin: 0 0 34px; max-width: 115mm; }
.cover .who { font-size: 11pt; font-weight: 600; }
.cover .when { color: #6b7280; font-size: 10pt; margin-top: 2px; }
.facts { display: flex; gap: 10mm; margin-top: 30mm; }
.fact .n { font-size: 20pt; font-weight: 700; color: #4338ca; }
.fact .l { font-size: 9pt; color: #6b7280; text-transform: uppercase; letter-spacing: 0.6pt; }

/* ---- заголовки разделов ---- */
h2.section { font-size: 16pt; margin: 0 0 4px; padding-bottom: 8px; border-bottom: 2px solid #e5e7f0; }
h2.section + .hint { color: #6b7280; font-size: 9.5pt; margin: 0 0 16px; }
.day { font-size: 10pt; font-weight: 700; color: #4338ca; margin: 16px 0 8px;
       text-transform: none; page-break-after: avoid; }

/* ---- промпт ---- */
.item { display: grid; grid-template-columns: 11mm 1fr; gap: 4mm; margin: 0 0 7px;
        page-break-inside: avoid; }
.num { font-size: 9pt; font-weight: 700; color: #a5aec4; text-align: right; padding-top: 7px; }
.card { background: #f7f8fc; border: 1px solid #e7e9f3; border-left: 3px solid #6366f1;
        border-radius: 8px; padding: 9px 12px; }
.time { font-size: 8.5pt; color: #8b93a7; margin-bottom: 3px; }
.text { white-space: pre-wrap; word-break: break-word; }
.decoded { margin-top: 6px; padding-top: 6px; border-top: 1px dashed #d8dce9;
           font-size: 9.5pt; color: #4b5563; }
.decoded b { color: #6366f1; font-weight: 600; }

/* ---- дизайн сайта ---- */
.shots { page-break-before: always; }
.shot { page-break-inside: avoid; margin: 0 0 9mm; }
.shot img { width: 100%; display: block; border: 1px solid #e3e6f0; border-radius: 8px; }
.shot .cap { margin-top: 5px; font-size: 9pt; color: #6b7280; }
.shot .cap b { color: #4338ca; font-weight: 600; margin-right: 6px; }

/* ---- работа ---- */
.work { page-break-before: always; }
.commit { page-break-inside: avoid; margin-bottom: 11px; padding-left: 12px;
          border-left: 3px solid #a855f7; }
.commit .head { font-weight: 600; }
.commit .meta { font-size: 8.5pt; color: #8b93a7; margin-bottom: 3px; }
.commit .body { font-size: 9.5pt; color: #4b5563; white-space: pre-wrap; }
.foot { margin-top: 14mm; padding-top: 6px; border-top: 1px solid #e5e7f0;
        font-size: 8.5pt; color: #9aa1b2; }
"""


def render_html(prompts, commits, shots=()) -> str:
    esc = html.escape
    days = {}
    for when, text in prompts:
        days.setdefault(when.date(), []).append((when, text))

    parts = [f"""<!doctype html><html lang="ru"><head><meta charset="utf-8">
<title>{esc(TITLE)}</title><style>{CSS}</style></head><body>"""]

    first = min(prompts)[0] if prompts else datetime.now()
    last = max(prompts)[0] if prompts else datetime.now()
    shots = list(shots)
    parts.append(f"""<section class="cover">
  <div class="mark"></div>
  <h1>{esc(TITLE)}</h1>
  <p class="sub">{esc(SUBTITLE)}</p>
  <div class="who">{esc(AUTHOR)}</div>
  <div class="when">{esc(ru_date(first))} — {esc(ru_date(last))}</div>
  <div class="facts">
    <div class="fact"><div class="n">{len(prompts)}</div><div class="l">запросов</div></div>
    <div class="fact"><div class="n">{len(days)}</div><div class="l">дней работы</div></div>
    <div class="fact"><div class="n">{len(commits)}</div><div class="l">коммитов</div></div>
    <div class="fact"><div class="n">{len(shots)}</div><div class="l">экранов</div></div>
  </div>
</section>""")

    parts.append('<h2 class="section">Запросы</h2>'
                 '<p class="hint">В том порядке, в котором они были отправлены.</p>')
    n = 0
    for day in sorted(days):
        parts.append(f'<div class="day">{esc(ru_date(datetime.combine(day, datetime.min.time())))}</div>')
        for when, text in days[day]:
            n += 1
            dec = decode_layout(text)
            extra = (f'<div class="decoded"><b>Расшифровка раскладки:</b> {esc(dec)}</div>') if dec else ""
            parts.append(f"""<div class="item"><div class="num">{n}</div>
  <div class="card"><div class="time">{when:%H:%M}</div>
    <div class="text">{esc(text)}</div>{extra}</div></div>""")

    if shots:
        parts.append('<section class="shots"><h2 class="section">Дизайн сайта</h2>'
                     '<p class="hint">Снимки рабочих страниц, а не макеты: так сайт выглядит сейчас.</p>')
        for i, (path, caption) in enumerate(shots, 1):
            b64 = base64.b64encode(io.open(path, "rb").read()).decode("ascii")
            parts.append(f"""<figure class="shot"><img src="data:image/png;base64,{b64}" alt="{esc(caption)}">
  <figcaption class="cap"><b>{i}.</b>{esc(caption)}</figcaption></figure>""")
        parts.append("</section>")

    if commits:
        parts.append('<section class="work"><h2 class="section">Выполненная работа</h2>'
                     '<p class="hint">История изменений проекта, новые сверху.</p>')
        for date, sha, subject, body in commits:
            bodyhtml = f'<div class="body">{esc(body)}</div>' if body else ""
            parts.append(f"""<div class="commit"><div class="meta">{esc(date)} · {esc(sha)}</div>
  <div class="head">{esc(subject)}</div>{bodyhtml}</div>""")
        parts.append("</section>")

    parts.append(f'<div class="foot">Собрано автоматически {ru_date(datetime.now())} '
                 f'в {datetime.now():%H:%M} · {esc(os.path.basename(OUT_PDF))}</div>')
    parts.append("</body></html>")
    return "\n".join(parts)


def main() -> int:
    prompts, commits, shots = read_prompts(), read_commits(), read_shots()
    if not prompts:
        print("prompts.log пуст — PDF не собран", file=sys.stderr)
        return 1

    tmp = os.path.join(os.environ.get("TEMP", ROOT), "game1-work-log.html")
    io.open(tmp, "w", encoding="utf-8").write(render_html(prompts, commits, shots))

    browser = next((p for p in EDGES if os.path.exists(p)), None)
    if browser is None:
        print("не найден Edge или Chrome для печати в PDF", file=sys.stderr)
        return 2

    os.makedirs(OUT_DIR, exist_ok=True)
    done = subprocess.run([browser, "--headless", "--disable-gpu", "--no-pdf-header-footer",
                           f"--print-to-pdf={OUT_PDF}", "--print-to-pdf-no-header",
                           f"file:///{tmp.replace(os.sep, '/')}"],
                          capture_output=True, text=True, timeout=180)
    if not os.path.exists(OUT_PDF):
        print(done.stderr[-600:] or "печать не удалась", file=sys.stderr)
        return 3
    print(f"{OUT_PDF} · промптов: {len(prompts)} · коммитов: {len(commits)} · "
          f"экранов: {len(shots)} · {os.path.getsize(OUT_PDF) // 1024} КБ")
    return 0


if __name__ == "__main__":
    sys.exit(main())
