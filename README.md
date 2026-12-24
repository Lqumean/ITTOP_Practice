# Модуль 4.2 `India` — личные и групповые чаты (`TOP Workspace`)

Папка учебного проекта команды **India** по практике ПМ.01 («Разработка модулей программного обеспечения для компьютерных систем», Академия ТОП, специальность `09.02.07`).

> **Текущий этап:** `24.12.2026` (**КТ №3 — Документация и релизная сборка**) — готовы код, ER-диаграмма, SQL, 8/8 автотестов, техническое описание, руководство пользователя и полный реестр ссылок к защите `25.12`.

---

## Состав команды `India`
* **Иванов Кирилл Константинович** (`9/3-РПО-24/2`) — личный рабочий трек в Битрикс24 и разработка модуля чатов.
* **Госсен Александр Сергеевич** (`9/3-РПО-24/2`)
* **Мустафаев Максим Арифович** (`9/3-РПО-24/2`)

*(В Битрикс24 отчётность и задачи ведутся в группе `India` в режиме обычных задач на Александра Феоктистова.)*

---

## Материалы за 16.12.2026 (Старт)

| Задача Б24 | Что сделано | Файлы |
|---|---|---|
| **`#721`** | Декомпозиция ТЗ модуля `4.2`, карта межкомандных зависимостей `Echo ↔ India` и личный план разработки на `16–25.12.2026` | [`docs/01_TZ_DECOMPOSITION_AND_PLAN.md`](./docs/01_TZ_DECOMPOSITION_AND_PLAN.md) |
| **`#723`** | Проектирование автономной схемы БД (`Chats`, `ChatMembers`, `Messages`, `MessageReadStatuses`), ER-модель и входной контракт пользователя (`Echo ↔ India`) | [`docs/02_DB_SCHEMA_AND_ECHO_CONTRACT.md`](./docs/02_DB_SCHEMA_AND_ECHO_CONTRACT.md), [`contracts/ChatContracts.cs`](./contracts/ChatContracts.cs) |
| **`#725`** | Архитектура WPF-модуля (`UserControl` + слои данных/сервисов), черновые SQL-шаблоны таблиц и запросов, регламент работы в Битрикс24 и Git | [`docs/03_WPF_ARCHITECTURE.md`](./docs/03_WPF_ARCHITECTURE.md), [`sql/00_draft_schema_mssql.sql`](./sql/00_draft_schema_mssql.sql), [`sql/01_draft_queries.sql`](./sql/01_draft_queries.sql), [`docs/04_BITRIX24_AND_GIT_REGULATIONS.md`](./docs/04_BITRIX24_AND_GIT_REGULATIONS.md) |

---

## Материалы за 17.12.2026 (КТ №1 — Структура данных и БД)
| Артефакт | Описание | Файл |
|---|---|---|
| Финальная ER-диаграмма и описание таблиц | Полное описание `Chats`, `ChatMembers`, `Messages`, `MessageReadStatuses`, индексов и ограничений | [`docs/05_ER_DIAGRAM_AND_TABLES.md`](./docs/05_ER_DIAGRAM_AND_TABLES.md) |
| Идемпотентный SQL-скрипт создания схемы | Создание таблиц с `PK/FK/CHECK` и безопасной заглушкой `dbo.Users` (только если нет таблицы `Echo`) | [`sql/02_create_schema_final.sql`](./sql/02_create_schema_final.sql) |
| Тестовые данные (`seed`) | 3 пользователя, 3 типа чатов (`Direct`, `Team`, `Corporate`), переписка, статусы прочтения + проверочные `SELECT` | [`sql/03_seed_test_data.sql`](./sql/03_seed_test_data.sql) |

---

## Материалы за 18.12.2026 (Каркас WPF и слой доступа к данным)
* Проект: [`src/India.ChatModule/India.ChatModule.csproj`](./src/India.ChatModule/India.ChatModule.csproj) (`.NET 10`, WPF, **0 ошибок / 0 предупреждений**).
* Слои:
  * `Contracts` — подключён общий контракт [`contracts/ChatContracts.cs`](./contracts/ChatContracts.cs).
  * `Services` — `DatabaseOptions.cs`, `IChatRepository.cs`, `InMemoryChatRepository.cs` (автономный стенд с данными, совпадающими с `03_seed_test_data.sql`), `ChatService.cs` (валидация ввода, проверка прав и обработка ошибок БД).
  * `ViewModels` — `RelayCommand.cs`, `ChatViewModel.cs` (`INotifyPropertyChanged`, список чатов, лента сообщений, отправка, отметка прочтения, статус/ошибки).
  * `Views` — `ChatModuleControl.xaml/.cs` (`UserControl` для встраивания в общий клиент `TOP Workspace`) + автономный хост `MainWindow.xaml/.cs`.

### Сборка и запуск
```powershell
dotnet build "src\India.ChatModule\India.ChatModule.csproj" --configuration Release
dotnet run --project "src\India.ChatModule\India.ChatModule.csproj"
```

---

## Материалы за 19.12.2026 (Личные чаты 1-на-1 и история сообщений)
* `ViewModels/ChatViewModel.cs`: загрузка активных пользователей через `IUserDirectoryProvider`, переключение текущего пользователя, открытие/создание личного чата 1-на-1 без дублирования (`OpenOrCreateDirectChatAsync`), сброс `UnreadCount` в списке при прочтении и обновление превью последнего сообщения при отправке.
* `Views/ChatModuleControl.xaml`: панель переключения текущего пользователя, блок выбора собеседника «Новый личный чат (1-на-1)», формат времени сообщений `dd.MM HH:mm` и бейдж непрочитанных.

---

## Материалы за 20.12.2026 (Отправка сообщений, валидация и автообновление)
* `ViewModels/ChatViewModel.cs`: таймер автообновления ленты (`DispatcherTimer`, интервал 3 сек, переключатель `Автообновление`, безопасная остановка при `Unloaded`), живой счётчик символов `0 / 2000` и валидация пустого/слишком длинного текста.
* `Views/ChatModuleControl.xaml/.cs`: отправка сообщения по `Enter`, чекбокс `Автообновление` и отображение счётчика символов.

## Материалы за 21.12.2026 (Групповые чаты `Team`/`Corporate`, участники и непрочитанные)
* `Services/IChatRepository.cs`, `InMemoryChatRepository.cs`, `ChatService.cs`: методы `GetChatMembersAsync`, `AddChatMemberAsync` (с проверками доступа, существования чата и запретом добавления в `Direct`-чат).
* `ViewModels/ChatViewModel.cs` и `Views/ChatModuleControl.xaml`: форма создания чатов `Team`/`Corporate`, панель участников выбранного чата с добавлением нового участника и общий бейдж `Непрочитанных: N` в шапке.

---

## Материалы за 22.12.2026 (КТ №2 — Основной функционал / MVP)
* `src/India.ChatModule/Services/ChatModuleFactory.cs` — фабрика встраивания модуля в общую оболочку `TOP Workspace` с передачей `CurrentUserContext` и `IUserDirectoryProvider` от `Echo`.
* `docs/06_MVP_STATUS_AND_LIMITATIONS.md` — статус MVP: таблица реализованных/нереализованных функций, известные ограничения, пример встраивания и 4 сценария демонстрации.

---

## Материалы за 23.12.2026 (Тестирование и журнал ошибок)
* `tests/India.ChatModule.SmokeTests/` — консольный набор из **8 автотестов** (`TC-01`–`TC-08`: все 3 типа чатов, статусы прочтения, валидация, `NotFound`/`AccessDenied`, запрет добавления в `Direct` и имитация отказа БД). Результат прогона: **`8 passed, 0 failed`**.
* `docs/07_TEST_CASES_AND_BUG_LOG.md` — оформленная таблица тест-кейсов (ожидаемый/фактический результат) и журнал найденных/исправленных ошибок (`BUG-I01`–`BUG-I04`).

```powershell
dotnet run --project "tests\India.ChatModule.SmokeTests\India.ChatModule.SmokeTests.csproj" --configuration Release
```

---

## Материалы за 24.12.2026 (КТ №3 — Документация и релизная сборка)
* `docs/08_TECHNICAL_DESCRIPTION_AND_USER_GUIDE.md` — техническое описание архитектуры/компонентов, сводка БД и руководство пользователя.
* `docs/09_DEFENSE_CHECKLIST_AND_LINKS.md` — реестр всех ссылок (GitHub-коммиты, задачи и отчёты Б24 за `16.12`–`24.12`), чек-лист готовности и сценарий выступления на защите `25.12`.

---

## Что нужно уточнить / доделать дальше
1. Согласовать с командой **`Echo`** (`9/3-РПО-24/1`) тип первичного ключа `UserId`, точное имя таблицы `Users` и строку/способ подключения к центральной БД.
2. Запустить `sql/02_create_schema_final.sql` и `sql/03_seed_test_data.sql` на реальной БД / LocalDB и сохранить скриншоты выполнения для КТ №1.
3. Получить недостающий лист методички (продолжение раздела `4.2` о групповых чатах).
