# Janus.Mud

**Целевая платформа:** .NET 11

**Зависимости:**

- [MudBlazor](https://www.nuget.org/packages/MudBlazor)
- [Dtoriki.Blazor.Localization](../../../core/Dtoriki.Blazor.Localization/docs/README.md)

[← Назад к обзору кодовой базы](../../../../../docs/src/README.md)

---

## Содержание

- [Назначение](#назначение)
- [Публичный API](#публичный-api)
- [Инварианты и правила](#инварианты-и-правила)
- [Сценарии использования](#сценарии-использования)
- [Обработка ошибок](#обработка-ошибок)
- [Ограничения и допущения](#ограничения-и-допущения)
- [Покрытие тестами](#покрытие-тестами)
- [Рекомендации по использованию](#рекомендации-по-использованию)

---

## Назначение

- Задаёт цвета и шрифт Janus для светлой и тёмной тем MudBlazor.
- Переключает тему и хранит выбор в браузере.
- Выводит переключатель языка страницы и меню профиля.
- Скрывает чувствительные данные и хранит этот выбор в браузере.
- Переводит подписи, которые MudBlazor добавляет сам.
- Показывает карточки каруселью со вкладками.
- Показывает версию приложения внизу экрана.
- Содержит каркас страниц входа и регистрации с анимированным рисунком.
- Содержит значки страницы для вкладки браузера и главного экрана.

---

## Публичный API

Классы:

- `AuthenticationFrame` — каркас страницы на весь экран: рисунок, логотип, название, место для формы (`ChildContent`), строка под карточкой (`Footer`), переключатели языка и темы.

- `JanusCarousel<TItem>` — карусель карточек со вкладками: выбранная в центре, соседние видны по бокам чуть позади неё.

- `JanusFlow` — рисунок: доходы стекаются к кругу Janus, расходы расходятся из него.

- `JanusLanguageSwitch` — переключатель языка: по кнопке на каждый язык из `BlazorLocalizationOptions.Languages`.

- `JanusProfileMenu` — меню профиля: имя, адрес, переключатели темы и языка и действия страницы (`ChildContent`).

- `JanusThemeProvider` — подключает тему MudBlazor и CSS-переменные, передаёт содержимому выбранный режим.
  Исключения: `JSException`.

- `JanusThemeSwitch` — переключатель светлой, системной и тёмной темы.
  Исключения: `JSException`.

- `JanusMask` — маска: `Protect` возвращает значение или отметку `MASK`, если значения скрыты.
  Исключения: `ArgumentNullException`.

- `JanusMaskProvider` — передаёт содержимому маску каскадным параметром и переключает её.

- `JanusMaskSwitch` — кнопка, которая скрывает и показывает данные.

- `JanusMaskedText` — текст, в котором на месте отметок стоит размытое слово «скрыто».

- `JanusMaskedField` — поле ввода: скрытое значение видно, только пока поле в фокусе.

- `JanusVersion` — неяркая подпись с версией приложения (`Assembly`) в правом нижнем углу экрана.

- `JanusPalette` — цвета одной темы. Готовые наборы — `Light` и `Dark`.

- `JanusTheme` — тема MudBlazor (`Theme`) и правила CSS с цветами обеих тем (`CssVariables`).

- `DependencyInjection` — метод расширения `AddJanusMud`: службы MudBlazor и перевод его подписей.

Перечисления:

- `JanusThemeMode` — режим темы: `System`, `Light`, `Dark`.

Статические файлы:

- `_content/Janus.Mud/janus-theme.js` — применяет сохранённую тему до первой отрисовки.

- `_content/Janus.Mud/janus.css` — шрифт Golos Text и оформление компонентов.

- `_content/Janus.Mud/janus-flow.js` — модуль рисунка, его загружает `JanusFlow`.

- `_content/Janus.Mud/janus-carousel.js` — модуль горизонтальной прокрутки, его загружает `JanusCarousel`.

- `_content/Janus.Mud/favicon.svg` и `favicon-32.png` — значок вкладки: векторный и растровый 32×32 с прозрачным фоном.

- `_content/Janus.Mud/apple-touch-icon.png` — значок 180×180 на тёмном фоне для главного экрана iPhone и iPad.

---

## Инварианты и правила

| Область | Условие | Гарантия |
|---------|---------|----------|
| Цвета | Любая тема | Заданы только в `JanusPalette` |
| Режим темы | Выбор не сделан | Действует тема операционной системы |
| Режим темы | Выбор сделан | Сохраняется после перезагрузки и передаётся в другие вкладки |
| Язык | Любой язык страницы | Кнопка языка названа на нём самом |
| Маска | Значения скрыты | Настоящий текст в разметку не попадает, длина отметки от него не зависит |
| Маска | Выбор сделан | Действует с первого вывода после перезагрузки |
| Маска | Подсказка или другой атрибут | Вместо размытого слова видны точки |
| Меню профиля | Значения скрыты | Имя, почта и первая буква имени не выводятся |
| Меню профиля | Нажата Esc или место вне меню | Меню закрывается |
| Карусель | Выбрана другая карточка | Введённое в остальных сохраняется, их поля недоступны |
| Карусель | Одна карточка | Вкладок и стрелок нет |
| Карусель | Горизонтальная прокрутка над ней | Одно движение листает одну карточку, вертикальная прокрутка листает страницу |
| Карусель | Ширина окна до 900 px | Стрелки и номер карточки стоят под ней, а не по бокам |
| Карусель | Высота карточек разная | Действует высота выбранной, соседние подрезаются под неё |
| Рисунок | Ширина окна до 900 px | Полоса высотой 250 px вверху страницы |
| Рисунок | Включено уменьшение движения | Один неподвижный кадр |
| Рисунок | Вкладка скрыта или компонент удалён | Анимация остановлена |
| Версия | Любая страница | Подпись не перехватывает нажатия |
| Карточка | `MudPaper` на верхнем уровне `ChildContent` | Фон, рамку и отступы задаёт каркас |
| Шрифт | Любая страница | Загружается из библиотеки, без внешних запросов |

```mermaid
flowchart LR
    Script[janus-theme.js] -->|data-janus-theme| Css[CSS-переменные]
    Provider[JanusThemeProvider] --> Css
    Script -->|действующая тема| Provider
    Switch[JanusThemeSwitch] --> Provider
    Css --> Flow[JanusFlow]
```

---

## Сценарии использования

Регистрация служб:

```csharp
services.AddLocalization();
services.AddJanusMud();
```

Подключение файлов в `head` страницы. Скрипт темы стоит перед стилями и загружается без `defer`:

```html
<script src="_content/Janus.Mud/janus-theme.js"></script>
<link rel="stylesheet" href="_content/MudBlazor/MudBlazor.min.css" />
<link rel="stylesheet" href="_content/Janus.Mud/janus.css" />
<link rel="icon" type="image/png" sizes="32x32" href="_content/Janus.Mud/favicon-32.png" />
<link rel="icon" type="image/svg+xml" href="_content/Janus.Mud/favicon.svg" />
<link rel="apple-touch-icon" href="_content/Janus.Mud/apple-touch-icon.png" />
```

Тема и язык в корневой разметке. Подключение языка описано в документации
[Dtoriki.Blazor.Localization](../../../core/Dtoriki.Blazor.Localization/docs/README.md#сценарии-использования):

```razor
<LanguageProvider>
    <JanusThemeProvider>
        @Body
    </JanusThemeProvider>
</LanguageProvider>
```

Маска размещается в корневой разметке, внутри `JanusThemeProvider`. Компонент получает её каскадным параметром:

```razor
<JanusMaskProvider>
    <JanusMaskSwitch />
    @Body
</JanusMaskProvider>
```

```razor
<JanusMaskedText Text="@Mask.Protect(number)" />

@code {
    [CascadingParameter]
    private JanusMask Mask { get; set; } = JanusMask.Visible;
}
```

Подпись с версией размещается один раз, в корневой разметке, внутри `JanusThemeProvider`:

```razor
<JanusVersion Assembly="@typeof(App).Assembly" />
```

Меню профиля с действием страницы:

```razor
<JanusProfileMenu Name="@name" Email="@email">
    <button type="button" @onclick="SignOut">Выйти</button>
</JanusProfileMenu>
```

Карусель. Содержимое карточки — один элемент разметки:

```razor
<JanusCarousel Items="_accounts" @bind-SelectedIndex="_selectedIndex" Label="Счета">
    <TabContent Context="account">@account.Name</TabContent>
    <ChildContent Context="account">
        <MudPaper>@account.Number</MudPaper>
    </ChildContent>
</JanusCarousel>
```

Страница в каркасе:

```razor
<AuthenticationFrame>
    <ChildContent>
        <MudPaper>
            <MudText Typo="Typo.h5" HtmlTag="h2">Вход в систему</MudText>
        </MudPaper>
    </ChildContent>
    <Footer>
        Нет учётной записи? <MudLink Href="/register">Зарегистрироваться</MudLink>
    </Footer>
</AuthenticationFrame>
```

---

## Обработка ошибок

| Ситуация | Метод | Поведение |
|----------|-------|-----------|
| На странице нет `janus-theme.js` | `JanusThemeProvider.SetModeAsync` | `JSException` |
| Рисунок не удалось запустить | `JanusFlow` | Предупреждение в журнале, страница работает |
| Модуль прокрутки не загрузился | `JanusCarousel` | Предупреждение в журнале, остальные способы работают |
| Соединение со страницей закрыто | `DisposeAsync` | Не выбрасывает |
| Хранилище браузера недоступно | `JanusThemeProvider.SetModeAsync` | Тема меняется до закрытия страницы |
| Хранилище браузера недоступно | `JanusMaskProvider.ToggleAsync` | Выбор действует до закрытия страницы |

---

## Ограничения и допущения

| Область | Ограничение |
|---------|------------|
| Рендеринг | Рисунок и переключатели работают только в интерактивном режиме |
| Каркас | Занимает весь экран, поэтому размещается вне контейнеров с отступами |
| Шрифт | Содержит кириллицу и латиницу, остальные символы выводит системный шрифт |
| Режим темы | Хранится отдельно для каждого адреса сайта |
| Маска | Работает только в браузере (WebAssembly), выбор в другие открытые вкладки не передаётся |
| Лицензия шрифта | SIL Open Font License 1.1, текст — в `wwwroot/fonts/LICENSE.txt` |

---

## Покрытие тестами

Разметку каркаса и переключателей, смену режима и правила CSS проверяют тесты `AuthenticationFrameTests`,
`JanusLanguageSwitchTests`, `JanusThemeSwitchTests`, `JanusThemeProviderTests` и `JanusThemeTests`,
меню профиля и перевод подписей MudBlazor — `JanusProfileMenuTests` и `JanusMudLocalizerTests`, маску — `JanusMaskTests`,
карусель — `JanusCarouselTests`, подпись с версией — `JanusVersionTests`. Рисование на холсте, движение пальцем и прокрутка тестами не покрыты.

---

## Рекомендации по использованию

- Размещать `JanusThemeProvider` один раз, в корневой разметке.
- Менять цвета только в `JanusPalette`.
- Выводить чувствительные значения через `JanusMask.Protect` и `JanusMaskedText`.
- Брать цвета в стилях страниц из переменных `--janus-*` и `--mud-palette-*`.

---

*© Janus — 2026.*
