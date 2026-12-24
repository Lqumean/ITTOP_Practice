# КТ №3 (`24.12.2026`) — Техническое описание и руководство пользователя

Модуль **4.2 «Личные и групповые чаты»** (`TOP Workspace`, команда `India`, личный трек Кирилла Иванова).
Репозиторий: `https://github.com/Lqumean/ITTOP_Practice` | Платформа: **C# / .NET 10 / WPF**.

---

## 1. Краткое техническое описание архитектуры

Модуль реализован как встраиваемый WPF-компонент (`UserControl`) по паттерну **MVVM** с чётким разделением слоёв:

| Слой | Файлы | Назначение |
|---|---|---|
| **Контракты (`Echo ↔ India`)** | `contracts/ChatContracts.cs` | Перечисления (`ChatType`, `ChatMemberRole`, `ChatOperationStatus`), DTO (`CurrentUserContext`, `ChatUserInfo`, `ChatSummaryDto`, `ChatMessageDto`, `ChatMemberDto`), интерфейсы `IUserDirectoryProvider`, `IChatService`, унифицированный `ChatOperationResult<T>`. |
| **Хранилище и SQL** | `sql/02_create_schema_final.sql`, `sql/03_seed_test_data.sql`, `Services/IChatRepository.cs`, `Services/InMemoryChatRepository.cs`, `Services/DatabaseOptions.cs` | Абстракция хранилища и схема MS SQL Server для 4 таблиц (`Chats`, `ChatMembers`, `Messages`, `MessageReadStatuses`). Автономный `InMemoryChatRepository` повторяет данные `seed`-скрипта. |
| **Бизнес-логика** | `Services/ChatService.cs`, `Services/ChatModuleFactory.cs` | Валидация ввода (непустой текст, длина `1..2000`), проверка существования чата и прав участника, запрет дублирования `Direct`-чатов и добавления 3-го участника в `Direct`, перехват сбоев БД (`DatabaseUnavailable`). Фабрика `ChatModuleFactory` подключает модуль в общий клиент `TOP Workspace`. |
| **Представление (WPF / MVVM)** | `ViewModels/ChatViewModel.cs`, `ViewModels/RelayCommand.cs`, `Views/ChatModuleControl.xaml/.cs`, `MainWindow.xaml/.cs` | Список чатов, панель создания `Direct`/`Team`/`Corporate` чатов, управление участниками, лента сообщений, счётчик символов (`0 / 2000`), отправка по `Enter`, автообновление `DispatcherTimer` (3 сек) и общий бейдж `Непрочитанных: N`. |
| **Тестирование** | `tests/India.ChatModule.SmokeTests/Program.cs` | 8 автоматизированных проверок (`TC-01`–`TC-08`), результат `Release`: **8 passed, 0 failed**. |

---

## 2. Сводка схемы базы данных (MS SQL Server)

Подробная ER-диаграмма и описание индексов — в [`docs/05_ER_DIAGRAM_AND_TABLES.md`](./05_ER_DIAGRAM_AND_TABLES.md).

* **`dbo.Chats`** — чаты (`ChatId` PK, `ChatType`: `Direct | Team | Corporate`, `Title` nullable для `Direct`, `TeamId` nullable, `CreatedByUserId` FK → `Users`, `CreatedAt`).
* **`dbo.ChatMembers`** — участники (`ChatId` PK/FK, `UserId` PK/FK → `Users`, `MemberRole`: `Member | Admin`, `JoinedAt`).
* **`dbo.Messages`** — сообщения (`MessageId` PK, `ChatId` FK, `SenderUserId` FK → `Users`, `Content` `1..2000`, `SentAt`).
* **`dbo.MessageReadStatuses`** — статусы прочтения (`MessageId` PK/FK, `UserId` PK/FK → `Users`, `IsRead`, `ReadAt` nullable).

---

## 3. Руководство пользователя

### Запуск автономной версии
```powershell
dotnet run --project "src\India.ChatModule\India.ChatModule.csproj" --configuration Release
```

### Основные операции
1. **Переключение пользователя (демо-режим):** в верхней панели справа выберите нужную учётную запись в выпадающем списке *«Пользователь»* — список чатов и счётчики непрочитанных автоматически пересчитаются.
2. **Открытие личного чата 1-на-1:** в левой колонке в блоке *«Новый личный чат (1-на-1)»* выберите собеседника и нажмите **«Открыть»**. Если диалог уже существует, откроется существующий чат без дублирования.
3. **Создание командного или корпоративного чата:** в блоке *«Создать групповой чат»* выберите тип (`Team` или `Corporate`), введите название и нажмите **«Создать чат»**.
4. **Управление участниками группового чата:** откройте чат `Team` или `Corporate` — над лентой отобразится список участников. Чтобы добавить сотрудника, выберите его в выпадающем списке справа и нажмите **«+ Участник»**. *(Для личных `Direct`-чатов добавление отключено.)*
5. **Отправка сообщений:** введите текст в поле снизу (рядом отображается счётчик символов `0 / 2000`), нажмите **`Enter`** или кнопку **«Отправить»**. Пустые сообщения и текст длиннее `2000` символов отклоняются с выводом понятного сообщения в строке состояния.
6. **Статусы прочтения и автообновление:** при открытии чата непрочитанные сообщения автоматически отмечаются прочитанными, а бейдж чата и общий счётчик **`Непрочитанных: N`** в шапке уменьшаются. Переключатель **«Автообновление»** в шапке включает/выключает опрос каждые 3 секунды.

### Обработка ошибочных ситуаций
* Пустое сообщение или превышение `2000` символов → блокировка кнопки / красное сообщение об ошибке в нижней строке состояния.
* Отсутствие чата / прав участника / сбой БД → `ChatService` возвращает `ChatOperationResult` со статусом `NotFound`, `AccessDenied` или `DatabaseUnavailable` без аварийного завершения приложения.
