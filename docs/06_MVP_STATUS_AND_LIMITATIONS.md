# КТ №2 (`22.12.2026`) — Статус MVP, ограничения и встраивание модуля `India`

Модуль **4.2 «Личные и групповые чаты»** (`TOP Workspace`, команда `India`, личный трек Кирилла Иванова).
Актуальный репозиторий: `https://github.com/Lqumean/ITTOP_Practice`.

## 1. Реализованные функции (MVP)
| Функция | Статус | Где реализовано |
|---|---|---|
| Контракт интеграции `Echo ↔ India` (`CurrentUserContext`, `ChatUserInfo`, `IUserDirectoryProvider`, `IChatService`) | ✅ Готово | `contracts/ChatContracts.cs` |
| Схема БД MS SQL Server (`Chats`, `ChatMembers`, `Messages`, `MessageReadStatuses`), ER-диаграмма и `seed` | ✅ Готово | `docs/05_ER_DIAGRAM_AND_TABLES.md`, `sql/02_create_schema_final.sql`, `sql/03_seed_test_data.sql` |
| Фабрика встраивания модуля в общий клиент `TOP Workspace` | ✅ Готово | `src/India.ChatModule/Services/ChatModuleFactory.cs` |
| Загрузка списка активных пользователей и переключение текущего пользователя (стенд 1-на-1) | ✅ Готово | `ViewModels/ChatViewModel.cs`, `Views/ChatModuleControl.xaml` |
| Личные чаты (`Direct`): открытие существующего без дублирования или создание нового | ✅ Готово | `ChatService.OpenOrCreateDirectChatAsync`, `InMemoryChatRepository` |
| Групповые и корпоративный чаты (`Team`, `Corporate`): создание, список участников, добавление участника | ✅ Готово | `ChatService.CreateGroupChatAsync`, `GetChatMembersAsync`, `AddChatMemberAsync` |
| Отправка сообщений по `Enter` и кнопке, валидация пустого/длинного текста (`0 / 2000`) | ✅ Готово | `ChatService.SendMessageAsync`, `ChatModuleControl.xaml/.cs` |
| Автообновление ленты и списка чатов по таймеру (`DispatcherTimer`, 3 сек) + переключатель | ✅ Готово | `ChatViewModel.cs` |
| Статусы прочтения (`MessageReadStatuses`), сброс непрочитанных при открытии и общий бейдж `Непрочитанных: N` | ✅ Готово | `ChatService.MarkChatAsReadAsync`, `ChatViewModel.cs` |
| Унифицированная обработка ошибок (`ValidationError`, `NotFound`, `AccessDenied`, `DatabaseUnavailable`) | ✅ Готово | `ChatContracts.cs`, `ChatService.cs` |

## 2. Нереализованные функции и известные ограничения
1. **Живое подключение к серверной БД MS SQL Server (`SqlChatRepository`):** пока используется автономный `InMemoryChatRepository`, поскольку от команды `Echo` и куратора ещё не переданы финальная строка подключения и тип `UserId` в общей базе.
2. **Удаление участников / переименование / удаление чатов и сообщений:** не входят в обязательный объём MVP; вынесены в возможные доработки после КТ №2.
3. **Вложения файлов и уведомления Windows:** не входят в обязательный объём модуля 4.2.
4. **Недостающая страница методички:** если будет передано продолжение раздела `4.2`, перечень требований будет досверен.

## 3. Инструкция встраивания в общий клиент `TOP Workspace`
```csharp
var currentUser = new CurrentUserContext(userId, login, displayName, isActive);
var (chatControl, chatViewModel) = ChatModuleFactory.Create(
    currentUser,
    databaseOptions,
    externalUserDirectoryFromEcho);

HostContainer.Content = chatControl;
await chatViewModel.InitializeAsync();
```

## 4. Сценарии демонстрации MVP
1. **Личный чат 1-на-1:** выбрать собеседника → нажать «Открыть» → убедиться, что повторное открытие не создаёт дубликат → отправить сообщение → переключить текущего пользователя → увидеть новое сообщение и увеличение счётчика непрочитанных.
2. **Командный / корпоративный чат:** указать название → выбрать `Team` или `Corporate` → «Создать чат» → добавить участника в панели «Участники».
3. **Статусы прочтения:** открыть чат с непрочитанными сообщениями → бейдж чата и общий счётчик `Непрочитанных: N` уменьшаются.
4. **Ошибочный сценарий / валидация:** попытка отправить пустое сообщение (кнопка недоступна) или текст длиннее 2000 символов (показывается понятное сообщение об ошибке в строке состояния).
