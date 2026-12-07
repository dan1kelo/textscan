# ТекстСкан

Програмна система розпізнавання та обробки тексту з документів (курсовий проєкт, АППЗ).

## Що потрібно встановити

1. **Visual Studio 2022** з робочим навантаженням «Розробка класичних застосунків .NET» (.NET 8).
2. **Tesseract OCR 5** для Windows (інсталятор UB Mannheim: github.com/UB-Mannheim/tesseract/wiki).
   Під час встановлення в розділі *Additional language data* позначте **Ukrainian** (і за бажанням Russian).
   Типовий шлях: `C:\Program Files\Tesseract-OCR\tesseract.exe` – програма знайде його сама.

## Запуск

1. Відкрийте `TextScan.sln` у Visual Studio.
2. Пакет `Microsoft.Data.Sqlite` відновиться автоматично (потрібен інтернет під час першої збірки).
3. Зробіть `TextScan` запускаємим проєктом і натисніть F5.
4. Тести: меню *Test → Run All Tests* (проєкт `TextScan.Tests`).

База даних і журнал помилок зберігаються в `%LOCALAPPDATA%\TextScan\`.

## Структура

| Папка | Рівень | Вміст |
|---|---|---|
| `UI` | інтерфейс користувача | `MainForm`, `HistoryForm`, `SettingsForm`, `FindReplaceForm`, `HelpForm`, `Dialogs` |
| `Services` | управління (бізнес-логіка) | `DocumentService`, `ImagePreprocessor`, `TesseractOcrEngine`, `TextPostProcessor`, `EntityExtractor`, `ExportService` |
| `Data` | дані | `IConnectionFactory`, `SqliteConnectionFactory`, `DatabaseInitializer`, `DocumentRepository`, `SettingsRepository` |
| `Models` | сутності предметної області | `DocumentRecord`, `ExtractedEntity`, `OcrResult`, `OcrWord`, `ProcessingOptions`, `TextStatistics`, `AppSettings` |

## Клавіші

F1 – довідка, F5 – розпізнати, F6 – очистити та проаналізувати, Ctrl+O – відкрити,
Ctrl+S – зберегти в історії, Ctrl+H – знайти і замінити, Ctrl+J – історія, Esc – скасувати.
