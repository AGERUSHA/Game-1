# EDU AI

Образовательная платформа для университета: курсы, тесты и задания, ИИ-тьютор, геймификация, игровая зона,
командные игры в реальном времени («Алтыбақан»), турниры и режим «Научи Мысықай». Интерфейс на русском,
казахском и английском.

## Стек

- ASP.NET Core MVC, .NET 10, Razor
- EF Core + SQL Server
- SignalR (командные игры, турнирная сетка), WebRTC (голосовой чат, звук идёт напрямую между игроками)
- ML.NET (классификатор объяснений «Научи Мысықай»)
- Фронтенд без фреймворков: `wwwroot/css/edu.css` (дизайн-система), Lucide, Chart.js, Three.js
- Тесты: xUnit + SQLite in-memory (`Game1.Tests`)

## Требования

- .NET SDK 10
- SQL Server (подойдёт Express или LocalDB)
- Необязательно: ключ Google Gemini или Anthropic Claude (ИИ), SMTP-сервер (письма), OAuth Google/Microsoft, TURN-сервер (голос через NAT)

## Запуск на своём компьютере

```bash
git clone <repo> && cd Game1
# строка подключения (по умолчанию: Server=localhost;Database=Game1Db;Trusted_Connection=True)
dotnet user-secrets --project Game1 set "ConnectionStrings:DefaultConnection" "Server=localhost;Database=Game1Db;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true"
dotnet run --project Game1 --launch-profile http
```

Сайт откроется на http://localhost:5177. В Windows можно просто запустить `start.bat`.
Пошаговая инструкция для всех (запуск, телефон, где какая игра): **[КАК_ЗАПУСТИТЬ.md](КАК_ЗАПУСТИТЬ.md)**.

**С телефона в той же Wi-Fi сети:** `start-phone.bat` (профиль `phone`, слушает `0.0.0.0:5177`) печатает адреса
вида `http://192.168.x.x:5177`. Сайт можно установить как приложение (PWA: `wwwroot/manifest.json`, `wwwroot/sw.js`).
Сервис-воркер кэширует только статику и офлайн-страницу, личные страницы не кэшируются.

При старте приложение само применяет миграции (`db.Database.Migrate()`) и заполняет пустую базу демо-курсами,
тестами и карточками. Существующие данные не удаляются; курсы преподавателей не изменяются.

В режиме Development на странице входа есть «быстрый вход» (студент, преподаватель, деканат, админ) — он работает
только для запросов с этого же компьютера и отключён в Production.

## Настройки (user-secrets или переменные окружения)

| Ключ | Назначение |
|---|---|
| `ConnectionStrings:DefaultConnection` | строка подключения к SQL Server |
| `SeedAdmin:Email`, `SeedAdmin:Password` | первый администратор, создаётся при старте, если его нет |
| `Gemini:ApiKey` или `Anthropic:ApiKey` | ИИ-тьютор, анализ ошибок, «Научи Мысықай» (без ключа ИИ-функции показывают понятную ошибку, остальное работает) |
| `Smtp:Host`, `Smtp:Port`, `Smtp:User`, `Smtp:Password`, `Smtp:From` | письма: коды подтверждения, приглашения, сброс пароля |
| `Authentication:Google:ClientId/ClientSecret` | вход через Google |
| `Authentication:Microsoft:ClientId/ClientSecret` | вход через Microsoft |
| `Voice:Stun`, `Voice:TurnUrl`, `Voice:TurnUser`, `Voice:TurnPassword` | серверы ICE для голосового чата (по умолчанию публичный STUN Google) |

Переменные окружения пишутся через двойное подчёркивание: `ConnectionStrings__DefaultConnection`, `Smtp__Host` и т. д.
Секреты не хранятся в репозитории.

## Тесты

```bash
dotnet test Game1.Tests
```

Покрыто: права доступа преподавателя / куратора / декана, приглашения, модель «Научи Мысықай» (BKT), правила
командных игр, Glicko-2 (сверено с примером из статьи Глікмана), турнирные сетки (посев, проходы, круговой формат),
жизненный цикл турнира на базе данных, технические поражения, защита CSV от формул.

CI (`.github/workflows/ci.yml`) на каждый push собирает проект (уязвимые пакеты валят сборку), запускает тесты и
проверяет, что миграции соответствуют модели.

## Развёртывание на сервере

1. Установите .NET 10 Runtime (ASP.NET Core) и SQL Server; создайте пустую базу и пользователя с правами `db_owner`.
2. Опубликуйте приложение: `dotnet publish Game1 -c Release -o /srv/eduai`.
3. Задайте переменные окружения: `ASPNETCORE_ENVIRONMENT=Production`, `ConnectionStrings__DefaultConnection`,
   `SeedAdmin__Email`, `SeedAdmin__Password` и при необходимости ключи из таблицы выше.
4. Запустите как службу (systemd / Windows Service / IIS) за обратным прокси с HTTPS (nginx, IIS, Caddy).
   Прокси должен пропускать WebSocket для `/hubs/game` (`Upgrade` / `Connection` заголовки в nginx).
   Заголовки `X-Forwarded-*` приложение принимает (`UseForwardedHeaders`).
5. Каталоги, которые нужно сохранять между обновлениями и включать в бэкап:
   `App_Data/` (сданные файлы студентов, модель Мысықай) и `wwwroot/uploads/` (аватары, файлы материалов курсов).
6. Бэкап базы: штатными средствами SQL Server (`BACKUP DATABASE`). Миграции при обновлении применяются автоматически;
   перед обновлением сделайте бэкап.

Проверка состояния: `GET /health` (база данных, ИИ, почта, диск) — подходит для мониторинга.

### Ограничения масштабирования

Комнаты командных игр хранятся в памяти одного процесса. Запускайте один экземпляр приложения; для нескольких
серверов понадобятся SignalR Redis backplane и общее хранилище комнат. Для голосового чата за строгим NAT нужен
TURN-сервер (например, coturn) — задайте `Voice:TurnUrl` и учётные данные.

## Роли

| Роль | Что доступно |
|---|---|
| Студент | курсы, тесты, задания, карточки, ИИ-тьютор, «Научи Мысықай», игровая зона, Алтыбақан, турниры |
| Староста | + страница своей группы |
| Преподаватель | свои курсы и секции, студия курса, проверка работ, аналитика, отчёты, разметка объяснений, банк заблуждений, турниры |
| Куратор | + свои группы |
| Деканат | показатели своего факультета, студенты в зоне риска, отчёты, структура групп |
| Администратор | всё выше, пользователи и импорт, роли, структура университета, модерация, модель Мысықай, журнал безопасности, настройки |

Права проверяются на сервере (атрибуты `[Authorize]`, `AccessService`, матрица `Services/Rbac.cs`).

## Структура

```
Game1/
  Controllers/   MVC-контроллеры (Student, Teacher, Dean, Admin, Party, Tournaments, Moderation, Teach, …)
  Hubs/          GameHub — SignalR-канал командных игр
  Services/      бизнес-логика: игры (Party*.cs), турниры, Glicko-2, ИИ, отчёты, приглашения, доступ
  Models/        сущности EF Core
  Data/          AppDbContext и демо-контент
  Migrations/    миграции EF Core
  Views/         Razor-представления
  wwwroot/       CSS, JS, библиотеки
Game1.Tests/     xUnit-тесты
```
