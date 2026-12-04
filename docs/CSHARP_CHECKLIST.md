# DeskPet — чеклист под C# (Windows виджет)

Стек-цель: **C# + WPF** (или WinUI), **.NET 10** (`net10.0-windows`), трей, прозрачное окно поверх рабочего стола, глобальный учёт активности.

Архитектура и контракты Core: `ARCHITECTURE.md`.

Отмечай по мере готовности. Порядок roughly = порядок реализации для v0.1 → дальше.

---

## 0. Каркас решения

- [x] Решение: `DeskPet.slnx` (.NET 10 solution)
- [x] Проект `DeskPet.App` — WPF (`net10.0-windows`), `WinExe`
- [x] Проект `DeskPet.Core` — доменная логика без UI (`net10.0`; состояние, формулы, сейв-модели)
- [x] Проект `DeskPet.Infrastructure` — hooks, power, file save (`net10.0-windows`)
- [x] Проект `DeskPet.Content` — JSON секретов / мета спрайтов
- [ ] (Опционально) отдельный `DeskPet.Hooks` — только если P/Invoke сильно разрастётся
- [x] Single-instance (Mutex), чтобы не запускалось два питомца
- [x] Автостарт с Windows (настройка, выкл по умолчанию; HKCU Run via `IAutostartService`)
- [x] Конфиг пользователя: `%AppData%/DeskPet/` (save, settings, logs)

---

## 1. Окно-питомец (desktop overlay)

- [x] Прозрачное окно без рамки (`AllowsTransparency`, `WindowStyle=None`)
- [x] Always on top (`Topmost`)
- [x] Не красть фокус при появлении / тике анимации
- [x] Позиция: над таскбаром / угол экрана; запоминать координаты
- [x] DPI-aware (PerMonitorV2), корректный размер на 100%/125%/150%
- [x] Click-through по умолчанию на «пустых» пикселях (WS_EX_TRANSPARENT / hit-test по альфе)
- [x] Клик по питомцу = взаимодействие (погладить / открыть меню), не прокликивать насквозь
- [x] Перетаскивание питомца мышью (опционально с зажатым модификатором)
- [x] Прятаться в фуллскрине игр (detect fullscreen / focus game) → режим тишины *(quiet visual, не hide; primary monitor)*
- [x] Мультимонитор: не теряться при отключении монитора *(clamp + `MonitorDeviceName` + DisplaySettingsChanged)*

---

## 2. Трей и UX оболочки

- [x] Иконка в system tray
- [x] Меню: Show / Hide / Do not disturb / Settings / Exit
- [x] Статус в меню: настроение / голод (кратко)
- [x] Закрытие окна ≠ выход из приложения (сворачивать в трей)
- [x] Окно настроек: имя, звук, автостарт, fullscreen quiet, quiet hours, opacity, secrets on/off, hotkey, privacy *(tray → Settings)*
- [x] Горячая клавиша «показать/скрыть» *(Ctrl+Shift+P, toggle in Settings)*

---

## 3. Рендер пиксель-арта

- [x] Спрайтшиты (PNG) + clip-driven animator (idle / eating + meta overlays) *(behavior Id → ClipId)*
- [ ] Полный набор эмоций PNG — см. `docs/ANIMATIONS.md` *(арт-бэклог; behaviors wired, clips placeholder)*
- [x] Тик анимации на DispatcherTimer / CompositionTarget, цель ~10–12 FPS для пикселя (не 60 без нужды)
- [x] Состояния визуала завязаны на `PetBehaviorRef` + needs / сон / ночь
- [x] День/ночь: смена idle или tint/палитры
- [x] Пузырь просьбы (еда/вода) — редко, не модально
- [x] Toast на domain events (`PetEventPresenter`)
- [x] CPU в idle: измерить; цель — минимальная нагрузка в фоне *(см. `docs/PERF.md`; timers stop on Hide)*

---

## 4. Глобальная активность (клики / клавиатура)

- [x] Low-level или raw input: мышиные клики (L/R) по системе
- [x] Клавиши: факт нажатия (не хранить произвольный текст)
- [x] Буфер «последних N символов» **только в RAM**, для матча секреток; не писать в лог/диск сырой текст
- [x] Игнор собственного окна / hotkeys приложения *(клики по HWND питомца)*
- [x] Пауза хуков в «Не мешать»? (или считать, но не реагировать UI — выбрать явно) *(считаем, UI молчит)*
- [x] Кап событий в секунду (антиспам / защита от макросов)
- [x] Корректный uninstall hooks при выходе (`UnhookWindowsHookEx` / dispose)
- [x] Права: работает без админа; документировать, если нужен accessibility exception

---

## 5. Время, день/ночь, сон ПК

- [x] Локальное время → фаза суток (утро/день/вечер/ночь)
- [x] Подписка на power events: `Sleep` / `Resume` / shutdown
- [x] При sleep: зафиксировать timestamp, перевести питомца в Sleeping
- [x] При wake: посчитать длительность сна → дрейф голода/настроения (мягкий)
- [x] Uptime сессии (сколько сидит за ПК с момента resume/login)
- [x] AFK-детектор (нет ввода N минут) → скука / сон наяву

---

## 6. Домен: состояние питомца (Core)

- [x] Модель: `Hunger`, `Mood`, `Energy`, `Thirst`, `Trust`
- [x] Behavior FSM: `PetBehaviorRef` + reaction slot (eating/happy/secret clips), **не** enum Visual *(канон расширяемости; см. ARCHITECTURE «content/strategy»; `.cursor/rules/extensible-behavior.mdc`)*
- [x] Input style / phase ambience — catalogs/tables, не enum+switch
- [x] Тик симуляции раз в N секунд (не на каждый клик)
- [x] Пассивный прирост энергии от кликов/клавиш с **капом в час**
- [x] Траты: голод растёт со временем бодрствования; настроение падает от AFK
- [x] Действие «покормить / дать воды»: тратит накопленную «квоту кликов» или ресурс
- [x] Опциональная цель: «осталось N кликов до миски» — UI-подсказка, не блок
- [x] Никакой permadeath; минимум = «грустит / спит»

---

## 7. Сейв / загрузка

- [x] JSON (или MessagePack) в `%AppData%/DeskPet/save.json`
- [x] Сохранять: статы, позиция окна, настройки, время последнего тика, флаги секретов, resources
- [x] Atomic write (temp + replace), чтобы не портить сейв при краше
- [x] Миграция версии сейва (`SaveVersion`) *(через v7: activity day/month/lifetime + words)*
- [x] Автосейв каждые N минут + на exit + на sleep

---

## 8. Режим «Не мешать»

- [x] Глобальный флаг DoNotDisturb
- [x] Нет пузырей, звуков, topmost-миганий
- [x] Активность всё ещё копится (предпочтительно)
- [x] Авто-DND при fullscreen (настройка) *(временный quiet, не залипает DND)*
- [x] Визуал: «спит / сидит тихо» без просьб

---

## 9. v0.1 — критерии готово

**Статус продукта: v0.1 feature-complete + polish done.**

- [x] Питомец виден поверх окон, не крадёт фокус
- [x] Idle-анимации + сон + день/ночь *(PNG clips + behavior FSM)*
- [x] Клики/клавиши копят прогресс
- [x] Одна мягкая просьба еды/воды
- [x] Трей работает, выход чистый (хуки сняты)
- [x] Сейв переживает рестарт приложения и sleep ПК
- [x] В фоне не греет CPU заметно *(render ~11 FPS; `_renderTimer` стоп при Hide; quiet stride×3)* — замер: Task Manager idle с Hide vs Show
- [x] Ручной смоук (процедура приёмки, не CI):
  1. Браузер/работа — пет сверху, pet/feed ок
  2. Fullscreen игра — quiet, без просьб/звука секретов
  3. Sleep/wake ПК — реакция wake, сейв цел
- [x] Click-through по пустым пикселям *(alpha sample + `WS_EX_TRANSPARENT`)*
- [x] Окно настроек / автостарт *(закрыто в v1.0)*

---

## 10. v0.3 — характер

**Статус продукта: v0.3 feature-complete.**

- [x] `Trust` растёт от регулярной заботы, не от спама *(cooldown pet + hourly cap)*
- [x] Классификатор стиля ввода: steady typing vs click chaos (простые эвристики)
- [x] Разные реакции утро/вечер/ночь
- [x] Сообщение/анимация после долгого сна ПК *(missed_you ≥6h; AFK ≥1h)*
- [x] 3–5 косметик как data (ещё без магазина) *(4 stubs в `cosmetics.v0.json`)*
- [x] Звук off by default в DND *(`GatedSoundService`: mute при quiet / `!SoundEnabled`)*

---

## 11. v0.5 — секретки (Mystery)

**Статус продукта: v0.5 feature-complete.**

- [x] Таблица секретов: id, key sequences, условия, награда *(JSON + `IContentCatalog`)*
- [x] Детектор: ring window VK-кодов → match (`CompositeSecretMatcher`)
- [x] Ритуалы: N повторов одного слова *(seq×RepeatCount, kind=`ritual`)*
- [x] Альбом открытий в UI (название, текст, дата) *(трей → Album)*
- [x] Флаги `DiscoveredSecretIds` + `SecretDiscoveries` / `LoreDiscoveries` (save v3+)
- [x] Редкие визуальные реакции на секрет *(via `TriggerReaction` + toast)*
- [x] 12–20 секретов в контенте *(расширено в v1.0 до 45)*
- [x] 3–5 записей лора *(расширено в v1.0)*
- [x] Юнит-тесты на матчер секретов (без UI) *(+ ritual/contextual/joke/migration)*
- [x] Документ PRIVACY: `docs/PRIVACY.md`

---

## 12. v0.8 — idle-lite

**Статус продукта: v0.8 feature-complete.**

- [x] Ресурсы: coins / care / dreams *(wallet в `ProgressSave.Resources`; need-Energy отдельно)*
- [x] Hourly cap на пассивный фарм *(energy + coins от activity)*
- [x] Магазин/крафт 4–6 предметов (миски, игрушки) *(6 shop + 4 craft)*
- [x] Экран «уголок» (отдельное небольшое окно) *(трей → Corner)*
- [x] Косметика 10–20 штук *(14 в `cosmetics.v0.json`)*
- [x] Секретки могут выдавать ресурс/чертеж *(resource + optional `BlueprintId`)*
- [x] Trust влияет на шанс редкого дропа *(TrustCoinDropBonus на passive coins)*
- [x] Нет обязательных daily streaks

---

## 13. Инженерия и качество

- [x] Логирование только технических событий (Serilog / file), без кейлогов
- [x] Обработка исключений на границе хуков *(swallow + rate-limited `ILogger` warning)*
- [x] Юнит-тесты Core: тик симуляции, капы, sleep drift, secret matcher
- [x] Профилирование памяти после 8 часов idle *(процедура в `docs/PERF.md`; не CI soak)*
- [x] Простой publish (`publish.bat` → `dist/DeskPet`); подпись/MSI — вне скоупа v1.0
- [x] README: запуск, требования, приватность

---

## 14. v1.0 — цельный компаньон

**Статус продукта: v1.0 feature-complete.**

- [x] Окно настроек + автостарт + hotkey show/hide
- [x] Онбординг ~60с *(первый запуск, `OnboardingCompleted`)*
- [x] Секретки 30–50 *(45 в secrets.v0–v2)*
- [x] Lore + dreams journal *(lore×12, dreams×6)*
- [x] Альбом: табы Stats / Secrets / Lore / Dreams
- [x] Коллекция в уголке *(tab Collection: items + cosmetics)*
- [x] Мультимонитор recovery
- [x] Полировка CPU idle / memory notes (`docs/PERF.md`)
- [x] Publish script (`publish.bat`)

**Вне скоупа v1.0 (позже):** уникальные PNG для всех эмоций; code signing / MSI; Godot room; сезоны.  
Ведётся в [`BACKLOG.md`](BACKLOG.md) (у каждого пункта — блок **Настройки**). Гайд игрока: [`PLAYER_GUIDE.md`](PLAYER_GUIDE.md).

---

## 15. Предлагаемая структура папок

```
DeskPet/
  docs/
    GAME_DESIGN.md
    CSHARP_CHECKLIST.md
    ARCHITECTURE.md
  src/
    DeskPet.App/          # WPF UI, tray, overlay, events
    DeskPet.Core/         # pet sim, behavior FSM, secrets, save models
    DeskPet.Infrastructure/# hooks, power, file save, content catalog
    DeskPet.Content/      # secrets JSON, sprites + pet.meta.json
  tests/
    DeskPet.Core.Tests/
```

---

## 16. История срезов

v0.1–v0.8 — **выполнены**. **v1.0 feature-complete** (см. §14). Дальше: арт PNG, Godot museum, сезоны.
