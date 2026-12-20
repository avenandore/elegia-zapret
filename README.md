# Elegia Zapret

Неофициальная графическая оболочка для **Zapret от Flowseal** под Windows x64.

**Оригинал:** [Flowseal/zapret-discord-youtube](https://github.com/Flowseal/zapret-discord-youtube).

## Скачать

В [Releases](https://github.com/avenandore/elegia-zapret/releases) есть два архива:

- **win64** — оболочка с чистым официальным пакетом Flowseal 2.0.0.
- **gui-only-win64** — только оболочка, без файлов Zapret. Подходит, если хочешь скачать пакет Flowseal самостоятельно.

Для варианта **gui-only** распакуй оболочку, скачай [официальный ZIP Flowseal](https://github.com/Flowseal/zapret-discord-youtube/releases) и положи его содержимое в папку `engine` рядом с `Elegia Zapret.exe`. Файл `engine\service.bat` должен лежать прямо в `engine`, вместе с папками `bin`, `lists`, `utils`, `lua`. Затем запусти EXE и подтверди обычный запрос UAC. Служба сама не устанавливается.

Тестировалось со штатным Flowseal 2.0.0. Совместимость с другими форками не заявлена: у них могут отличаться номера и смысл пунктов. Оболочка проверяет структуру меню и не запускает неизвестные команды. Это проверка совместимости, не замена проверке источника файлов.

Версия с движком содержит только оригинальный пакет, без пользовательских списков и настроек. Сервис, системный hosts и другие настройки меняются только по действиям в интерфейсе. Комплект не подписан цифровой подписью.

## Сборка

`build.ps1` собирает EXE в Windows с установленным .NET Framework 4. Сведения о компонентах: [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt).
