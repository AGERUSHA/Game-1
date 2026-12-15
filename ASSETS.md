# Иллюстрации: что нужно и готовые промпты

Сейчас интерфейс обходится без картинок: SVG-остров, градиенты, иконки Lucide и эмодзи. Ниже список
иллюстраций, которые сделают сайт богаче, и промпт для каждой, чтобы все картинки получились в одном стиле.
Готовые файлы кладите в `Game1/wwwroot/img/world/` под указанными именами.

## Требования к файлам

- Формат WebP, фоны 1600×900, объекты 512×512 с прозрачным фоном.
- В разметке: `loading="lazy"`, явные `width` / `height`, `alt` на трёх языках через `L.T(...)`.
- Вся первая загрузка `/World` вместе с картинками — не больше 1,5 МБ.
- Пока картинки нет, остаётся текущая заглушка (градиент, иконка, эмодзи), поэтому интерфейс не ломается.

## Базовый стиль (добавляется к каждому промпту)

> stylized anime cartoon mobile game art, soft cel shading, vibrant saturated colors, purple-indigo magical evening sky,
> warm golden rim light, clean shapes, high detail, no text, no logo, transparent background

Для фонов вместо «transparent background» пишите «full scene background, 16:9».

## Мир и остров

| Файл | Промпт (+ базовый стиль) |
|---|---|
| `world-day.webp` | floating university campus island above clouds, daytime, glowing paths between buildings, full scene background, 16:9 |
| `world-night.webp` | the same floating university campus island at night, lanterns, stars, glowing windows, full scene background, 16:9 |
| `island-day.webp` | small tropical island seen from above at a slight angle, sand ring, green center, palm trees, calm turquoise sea, full scene background, 16:9 |
| `island-night.webp` | the same tropical island at night, moonlight on the water, warm lights, full scene background, 16:9 |

## Места острова: 6 мест × 3 стадии

Стадия 1 — разрушено, стадия 2 — частично восстановлено, стадия 3 — полностью готово.

| Файл | Промпт |
|---|---|
| `house-1/2/3.webp` | cozy main house on a tropical island: 1) broken roof and planks, 2) repaired walls and scaffolding, 3) finished cottage with flowers |
| `garden-1/2/3.webp` | island garden: 1) dry soil and weeds, 2) young sprouts and a fence, 3) blooming garden with fruit trees |
| `pool-1/2/3.webp` | pool: 1) empty cracked pool, 2) tiled pool being filled, 3) sparkling pool with a float ring and loungers |
| `cafe-1/2/3.webp` | island café: 1) empty wooden stall, 2) stall with an awning, 3) busy café with lights and a coffee machine |
| `lab-1/2/3.webp` | robot lab: 1) abandoned shed with scrap, 2) workbench with a half-built robot, 3) glowing lab with a friendly robot |
| `harbor-1/2/3.webp` | harbor: 1) broken pier, 2) fixed pier with a rowboat, 3) harbor with a sailboat and a lighthouse |

## Обложки игр (16:9, 1280×720)

Тема каждой обложки — то, чему учит игра. Персонаж на обложке — котёнок Мысықай.

| Файл | Промпт |
|---|---|
| `game-kodl.webp` | letter tiles flipping green and yellow, a kitten detective with a magnifier |
| `game-bughunt.webp` | cute bugs hiding in lines of glowing code, a kitten with a net |
| `game-output.webp` | a console window printing a mysterious result, a curious kitten |
| `game-puzzle.webp` | floating code blocks snapping together like puzzle pieces |
| `game-sqldet.webp` | noir detective office with database tables on a corkboard, a kitten in a trench coat |
| `game-sort.webp` | colorful bars lining up from short to tall, a kitten conductor |
| `game-robot.webp` | a small robot on a grid of tiles following arrow commands |
| `game-regex.webp` | a ninja kitten slicing through strings of characters |
| `game-blitz.webp` | lightning bolts and quiz cards flying, a timer clock |
| `game-garden.webp` | a glass greenhouse where plants are aligned by CSS flexbox grids |
| `game-truefalse.webp` | two big glowing buttons, green check and red cross |
| `game-pairs.webp` | memory cards with code symbols flipping over |
| `game-oddone.webp` | four items in a row, one glowing differently |
| `game-scramble.webp` | letters swirling in the air forming a word |
| `game-match3.webp` | shiny gems shaped like code symbols on a board, tropical island background |
| `game-cyberlock.webp` | a futuristic vault door with logic switches and glowing && || ! symbols |

## Командные игры (Алтыбақан)

| Файл | Промпт |
|---|---|
| `role-hacker.webp`, `role-admin.webp`, `role-auditor.webp`, `role-tester.webp` | role cards for «Тёмная сессия»: hooded hacker kitten / admin kitten with a shield / auditor kitten with a magnifier / tester kitten with a bug jar; tarot-card frame |
| `spy-*.webp` (30 шт.) | locations for «Кто шпион?»: university library, server room, canteen, lecture hall, hackathon, etc.; можно заменить иконками |

## Награды и валюты

| Файл | Промпт |
|---|---|
| `chest-common/rare/epic/legendary.webp` | treasure chest: wooden / silver / purple crystal / golden with glowing runes |
| `cup-daily.webp`, `cup-weekly.webp` | trophy cups: small bronze-gold daily cup / big golden weekly championship cup |
| `coin.webp`, `star.webp`, `xp.webp` | currency icons: gold coin with a code bracket emblem / shining star / blue lightning bolt |

## Маскот Мысықай

| Файл | Промпт |
|---|---|
| `kitten-hi.webp`, `kitten-think.webp`, `kitten-happy.webp`, `kitten-sad.webp`, `kitten-sleep.webp`, `kitten-teach.webp` | a cute small kitten student mascot with big eyes and a tiny scarf in six poses: waving hello / thinking with a paw on the chin / jumping with joy / sad with ears down / sleeping on a book / pointing at a blackboard |
