# DeskPet — бэклог после v1.0

Канон: **v1.0 feature-complete** (игровой цикл, настройки, альбом, idle-lite).  
Этот файл — единый список того, чего **ещё нет** для «полной» картинки продукта.

Правило: у каждого пункта есть блок **Настройки** — что уже есть в UI / что нужно добавить, когда пункт закроют.  
Не плодить enum поведения: контент / таблицы / id (см. `.cursor/rules/extensible-behavior.mdc`).

Связанные детальные доки:

| Тема | Документ |
|------|----------|
| PNG / клипы | [`ANIMATIONS.md`](ANIMATIONS.md) |
| Приватность | [`PRIVACY.md`](PRIVACY.md) |
| CPU / memory | [`PERF.md`](PERF.md) |
| Как играть | [`PLAYER_GUIDE.md`](PLAYER_GUIDE.md) |
| Дизайн / roadmap | [`GAME_DESIGN.md`](GAME_DESIGN.md) |

---

## Обновление Windows

Готово: уникальные анимации эмоций, фаз и секретов (B1), спрайты аксессуаров (B2), сигналы с регулировкой громкости (B3), смена горячей клавиши (B4), три окраса с общим прогрессом (часть B5), уведомления и подсказки (B6), масштаб и исправление DPI (часть B7). Добавлены игра с клубком и прогулка по запросу.

Отдельными расширениями остаются сезоны и обмен кодами, музей, независимые питомцы/эволюции, подписанный установщик и порты. Подробные блоки ниже сохраняют исходный замысел; текущее управление описано в PLAYER_GUIDE.

## Сводка

| # | Пункт | Статус | Настройки сейчас |
|---|--------|--------|------------------|
| B1 | Уникальные PNG эмоций | готово | Reduce motion, reaction symbols, night tint |
| B2 | Косметика как слой/арт | готово | Equip в Уголке; слой можно скрыть в Settings |
| B3 | Звук: реальный SFX | готово | Sound enabled, volume, авто-пауза в Quiet |
| B4 | Горячая клавиша: смена сочетания | готово | Настраиваемое сочетание и предупреждение о конфликте |
| B5 | Выбор животного / имя | частично | Три окраса и имя; отдельные питомцы не реализованы |
| B6 | Секреты: pause / hint mode | готово | Переключатели поиска, уведомлений и подсказок в альбоме |
| B7 | Прозрачность / масштаб питомца | частично | Quiet opacity, часы, масштаб; без ручного выбора монитора |
| B8 | Сезоны / кодовые слова друзей | открыт | нет |
| B9 | Godot/Unity комната-музей | открыт | нет (отдельное app) |
| B10 | Второе животное / эволюции | открыт | нет |
| B11 | Установщик + подпись | открыт | `publish.bat` только |
| B12 | macOS / не-Windows | открыт | — |
| B13 | Split `DeskPet.Hooks` | опционально | — |

---

## B1 — Уникальные PNG эмоций

**Зачем:** сейчас `sleep` / `bored` / `happy` / `asking` / фазы — placeholder на `idle` (+ overlays).  
**Детали:** [`ANIMATIONS.md`](ANIMATIONS.md) P0–P2.

**Настройки (нужны при закрытии пункта)**

| Setting | Зачем | Сейчас |
|---------|-------|--------|
| Animation quality / reduce motion | меньше FPS или статичный кадр | нет |
| Show overlays (hearts / Z / ask) | выкл глифы | нет (всегда on) |
| Night tint strength | сила ночного veil | нет (fixed) |

**Уже связано:** Quiet/DND → opacity; Hide → stop timers (`PERF.md`).

---

## B2 — Косметика как отдельный арт / layer

**Зачем:** 14 косметик есть как data + reuse overlay; нет уникальных PNG-слоёв.  
**Где:** Уголок → Cosmetics / Collection.

**Настройки**

| Setting | Зачем | Сейчас |
|---------|-------|--------|
| Auto-equip on unlock | сразу надеть новую косметику | частично (trust auto-equip в sim) |
| Hide cosmetics overlay | только «голый» спрайт | нет |
| Prefer low-contrast cosmetics | доступность | нет |

---

## B3 — Реальный звук (SFX)

**Зачем:** `ISoundService` + gate есть; player = NoOp.  
**Тосты/cue ids:** wake, care, secret, shop, phase…

**Настройки**

| Setting | Зачем | Сейчас |
|---------|-------|--------|
| **Sound enabled** | master mute | **есть** (Settings) |
| Volume 0–100 | громкость | нет |
| Mute in Quiet/DND | уже в коде gate | поведение fixed (mute при quiet) |
| Per-cue toggles (secret / wake) | тонкая настройка | нет |

---

## B4 — Настраиваемая горячая клавиша

**Зачем:** сейчас только Ctrl+Shift+P on/off.

**Настройки**

| Setting | Зачем | Сейчас |
|---------|-------|--------|
| Enable toggle hotkey | вкл/выкл | **есть** |
| Custom chord (modifiers + key) | смена сочетания | нет |
| Conflict warning | если занято ОС | нет |

Онбординг / PLAYER_GUIDE: «enable/disable in Settings» — не «change chord».

---

## B5 — Выбор животного / отображаемое имя

**Зачем:** open decision в `GAME_DESIGN.md` (собака/кошка/имя).  
Save уже имеет `DisplayName` / `PetId`.

**Настройки**

| Setting | Зачем | Сейчас |
|---------|-------|--------|
| Pet species / sprite set | смена контент-пака | нет |
| Display name | имя в трее / уголке | **есть** (Settings → Pet) |
| Reset pet (soft) | новый сейв без wipe secrets? | нет |

---

## B6 — Секреты: контроль детекции

**Зачем:** матч только вне Quiet; privacy — ring в RAM.

**Настройки**

| Setting | Зачем | Сейчас |
|---------|-------|--------|
| Enable secret matching | полный выкл mystery | **есть** (Settings → Privacy) |
| Soft hints (toast «почти…») | помощь новичкам | нет |
| Show discovery toasts | уже toast on unlock | нет отдельного toggle |
| **Count activity in DND** | клики/клавиши без реакций | **есть** |
| Auto quiet fullscreen | нет secret match в игре | **есть** |

---

## B7 — Прозрачность / масштаб / позиция

**Зачем:** DPI есть; масштаб клипа fixed (`pixelScale` в meta).

**Настройки**

| Setting | Зачем | Сейчас |
|---------|-------|--------|
| Pixel scale 1×/2×/3× | размер на экране | нет (meta fixed) |
| Quiet opacity | насколько «приглушён» | **есть** (Settings → Quiet hours) |
| Scheduled quiet hours | тишина по расписанию | **есть** |
| Always on primary / sticky monitor | предпочтение монитора | частично (`MonitorDeviceName` save) |
| Click-through sensitivity | alpha threshold | нет (const) |

---

## B8 — Сезоны / обмен кодовыми словами

**Зачем:** social/seasonal слой (`GAME_DESIGN.md` позже v1).

**Настройки**

| Setting | Зачем | Сейчас |
|---------|-------|--------|
| Opt-in seasonal content | без сети по умолчанию | нет |
| Friend code words (local paste) | обмен без аккаунта | нет |
| Hide seasonal toasts | меньше шума | нет |

---

## B9 — Godot / Unity комната-музей

**Зачем:** отдельный consumer того же save (`ARCHITECTURE` v1+).

**Настройки** (в виджете + в комнате)

| Setting | Зачем | Сейчас |
|---------|-------|--------|
| Export / open museum | путь к save, launch | нет |
| Sync interval | как часто читать save | нет |
| Widget stays on top while museum open | UX | нет |

---

## B10 — Второе животное / эволюции

**Зачем:** смена спрайтсета / второй компаньон.

**Настройки**

| Setting | Зачем | Сейчас |
|---------|-------|--------|
| Active pet slot | какой питомец на столе | нет |
| Evolution stage (cosmetic, not permadeath) | визуал | нет |
| Shared vs separate wallets | economy | нет |

---

## B11 — Установщик и подпись

**Зачем:** `publish.bat` → zip folder; нет MSI/Store/signing.

**Настройки / артефакты**

| Item | Зачем | Сейчас |
|------|-------|--------|
| Autostart | HKCU Run | **есть** |
| Installer options (desktop shortcut) | setup UX | нет |
| Code signing | SmartScreen | нет |

---

## B12 — Не-Windows

**Зачем:** продукт Windows-only на старте.

**Настройки:** N/A до порта; при порте — те же SettingsSave через абстракции.

---

## B13 — Split `DeskPet.Hooks` (опционально)

Только если P/Invoke разрастётся. Настроек пользователя не требует.

---

## Уже закрыто в Settings (v1.0) — не бэклог

| Setting | Где |
|---------|-----|
| Sound enabled | Трей → Settings |
| Quiet in fullscreen | Settings |
| Hotkey Ctrl+Shift+P on/off | Settings |
| Start with Windows | Settings |
| Count activity in DND | Settings |
| Do not disturb | Трей (чекбокс) |

Полный UX: [`PLAYER_GUIDE.md`](PLAYER_GUIDE.md).

---

## Как обновлять

1. Закрыл пункт → `[x]` в сводке + короткая заметка «сделано / дата».  
2. Добавил настройку в UI → строка в таблице пункта + в PLAYER_GUIDE § Настройки.  
3. Арт клипа → ещё и [`ANIMATIONS.md`](ANIMATIONS.md) чеклист.
