# Каталог контента DeskPet

> **Спойлеры.** Полный список id, эффектов и способов добычи. Для игры без подсказок смотри Album / Corner после открытия.  
> Источник правды: `src/DeskPet.Content/**/*.json` (+ `sprites/pet.meta.json`). При расхождении верь JSON.

Как играть без спойлеров: [`PLAYER_GUIDE.md`](PLAYER_GUIDE.md).

---

## Сводка

| Контент | Кол-во | Файлы | Где в игре |
|---------|--------|-------|------------|
| Care actions | 2 | `care/care.v0.json` | ПКМ по пузырю / просьба; fish eat (`eating.two`) после Ceramic bowl |
| Cosmetics | 14 | `cosmetics/cosmetics.v0.json` | Corner → Cosmetics / Collection |
| Shop items | 6 | `shop/shop.v0.json` | Corner → Shop |
| Craft recipes | 4 | `shop/craft.v0.json` | Corner → Craft |
| Blueprints | 3 | выдаются магазином | нужны части рецептов |
| Lore | 12 | `lore/lore.v0`–`v2.json` | Album → Lore |
| Dreams | 6 | `dreams/dreams.v0.json` | Album → Dreams |
| Secrets | 45 | `secrets/secrets.v0`–`v2.json` | Album → Secrets |
| Behaviors / clips | см. meta | `sprites/pet.meta.json` | визуал / реакции |

**Ресурсы (не JSON-каталог, экономика симуляции):**

| Id | Как появляется | Куда тратится |
|----|----------------|---------------|
| **coins** | активность + секреты (+ Trust drip) | магазин, крафт, угощение (`treat`) |
| **care** | кормление / вода | магазин, крафт |
| **dreams** | сон ПК (≥ ~30 мин) | магазин, крафт |

---

## Care (`care/care.v0.json`)

Действия заботы. Просьба появляется, когда нужда ниже порога; закрыть можно ПКМ или ~40 системных кликов.

| Id | Пузырь | Эффект | Когда просит | Реакция |
|----|--------|--------|--------------|---------|
| `feed` | food / «Покормить» | hunger +0.28 (+0.05 на fish) | hunger ≤ 0.38 (prio 20) | `eating`; после **Ceramic bowl** — 30% `eating.two` |
| `water` | water / «Напоить» | thirst +0.18, energy +0.08 | thirst ≤ 0.32 (prio 10) | `drinking` |
| `treat` | — / «Угостить» | mood +0.12 · **50 coins** (без care-токена) | не просит — только Corner → Care | `happy` |

**Опциональные поля care:** `costs` (словарь ресурсов), `grantsCareToken` (default true; у treat — false).

**Fish meal (`eating.two`):** unlock через владение `item.bowl.ceramic` (купить в Shop или крафт Upgrade bowl). Пока миски нет — только обычный `eating`.

### Поля `reactionPool` (расширение без кода)

| Поле | Зачем |
|------|--------|
| `id` | behavior id (`pet.meta.json`) |
| `weight` | относительный шанс среди **открытых** entry |
| `requiresOwnedItemId` | optional; нужен owned shop item |
| `hungerBonus` / `moodBonus` / `energyBonus` / `thirstBonus` | плюс к дельтам care-действия, если выпал этот entry |

**Добавить новый вид еды/воды:**
1. PNG-папка + clip + behavior в `sprites/pet.meta.json`
2. Строка в `reactionPool` у `feed` или `water`
3. (опционально) shop/craft item как unlock
4. Не трогать Core / не добавлять enum

---

## Cosmetics (`cosmetics/cosmetics.v0.json`)

Визуал: поле `overlay` — reuse глифа (`hearts` / `sleepZ`), не отдельный PNG (см. BACKLOG B2).  
Экип: Corner → Cosmetics. Первая открытая часто auto-equip.

**Как открыть**

| Способ | Правило |
|--------|---------|
| **Trust** | `minTrust` задан → auto-unlock при Trust ≥ порога |
| **Shop** | покупка предмета с `grantsCosmeticId` |
| **Craft** | рецепт с `resultCosmeticId` |
| **Secret** | `reward.cosmeticId` (в текущих secrets — **нет**, канал в коде есть) |

Без `minTrust` — **только** shop/craft (trust сам не откроет).

| Id | Name | Overlay | Как добыть |
|----|------|---------|------------|
| `cosmetic.collar.red` | Red collar | hearts | Trust ≥ **0.25** |
| `cosmetic.bandana.sun` | Sun bandana | hearts | Trust ≥ **0.35** |
| `cosmetic.bow.blue` | Blue bow | — | Trust ≥ **0.40** |
| `cosmetic.flower.ear` | Ear flower | — | Trust ≥ **0.45** |
| `cosmetic.glasses.round` | Round glasses | — | Trust ≥ **0.50** |
| `cosmetic.hat.tiny` | Tiny hat | — | Trust ≥ **0.55** |
| `cosmetic.bell.gold` | Gold bell | hearts | Trust ≥ **0.65** |
| `cosmetic.scarf.night` | Night scarf | sleepZ | Trust ≥ **0.70** |
| `cosmetic.hoodie.soft` | Soft hoodie | — | Trust ≥ **0.80** |
| `cosmetic.badge.star` | Star badge | hearts | Trust ≥ **0.90** |
| `cosmetic.cap.pixel` | Pixel cap | — | Купить **Squeaky mouse** (`item.toy.mouse`) |
| `cosmetic.leaf.crown` | Leaf crown | — | Купить **Desk plant** (`item.plant.desk`) |
| `cosmetic.ribbon.dream` | Dream ribbon | sleepZ | Купить **Soft pillow** *или* крафт **Dream catcher** |
| `cosmetic.scarf.craft` | Crafted scarf | hearts | Крафт **Fancy toy set** (`recipe.toy.fancy`) |

---

## Shop (`shop/shop.v0.json`)

Покупка в Corner → Shop. Стоимость списывает ресурсы; эффект — владение предметом (+ опционально cosmetic / blueprint).

| Id | Name | Цена | Что даёт | Эффект на нужды |
|----|------|------|----------|-----------------|
| `item.bowl.wood` | Wooden bowl | 50 coins | blueprint `bp.bowl.upgrade`; mood +0.04 | hunger decay ×0.92 |
| `item.bowl.ceramic` | Ceramic bowl | 150 coins | заменяет `item.bowl.wood`; mood +0.06; unlock fish meal anim | hunger ×0.82, mood ×0.95 |
| `item.toy.ball` | Pixel ball | 60 coins + 20 care | mood +0.08 | mood decay ×0.88 |
| `item.toy.mouse` | Squeaky mouse | 100 coins | **cosmetic.cap.pixel** + blueprint `bp.toy.fancy`; mood +0.05 | mood ×0.90 |
| `item.pillow.soft` | Soft pillow | 30 coins + 40 dreams | **cosmetic.ribbon.dream**; mood +0.05 | mood ×0.85 |
| `item.plant.desk` | Desk plant | 120 coins + 10 care | **cosmetic.leaf.crown** + blueprint `bp.dream.catcher`; mood +0.04 | hunger ×0.96, mood ×0.92 |

`replacesOwnedIds`: ceramic снимает wood при покупке (апгрейд через магазин без крафта тоже возможен).

---

## Blueprints и Craft (`shop/craft.v0.json`)

Blueprint — флаг «рецепт известен». Без нужного bp крафт с `requiresBlueprintId` недоступен.

### Blueprints (3)

| Id | Откуда | Для рецепта |
|----|--------|-------------|
| `bp.bowl.upgrade` | купить Wooden bowl | `recipe.bowl.upgrade` |
| `bp.toy.fancy` | купить Squeaky mouse | `recipe.toy.fancy` |
| `bp.dream.catcher` | купить Desk plant | `recipe.dream.catcher` |

### Recipes (4)

| Id | Name | Blueprint | Стоимость | Съедает owned | Результат |
|----|------|-----------|-----------|---------------|-----------|
| `recipe.bowl.upgrade` | Upgrade bowl | `bp.bowl.upgrade` | 80 coins | `item.bowl.wood` | owned `item.bowl.ceramic` |
| `recipe.toy.fancy` | Fancy toy set | `bp.toy.fancy` | 50 coins + 30 care | ball + mouse | **cosmetic.scarf.craft** |
| `recipe.dream.catcher` | Dream catcher | `bp.dream.catcher` | 30 dreams + 50 care | — | **cosmetic.ribbon.dream** |
| `recipe.pillow.nest` | Pillow nest | *нет* | 40 coins + 20 dreams + 20 care | — | owned `item.pillow.soft` |

`recipe.pillow.nest` — альтернатива покупке подушки в магазине (магазин ещё и косметику даёт сразу; крафт только предмет).

---

## Lore (`lore/lore.v0`–`v2.json`)

Тексты в Album → Lore. Открываются **только** наградой секрета (`reward.loreId`). Повторно не выдаются.

| Id | Title | Как добыть (секрет) |
|----|-------|---------------------|
| `lore.first-word` | First Word | `secret.hungry` → HUNGRY |
| `lore.night-watch` | Night Watch | `secret.moon` → MOON (night) |
| `lore.after-sleep` | After Sleep | `secret.awake` → AWAKE (after sleep) |
| `lore.ritual-path` | Ritual Path | `secret.tap` → TAP ×3 |
| `lore.joke-book` | Joke Book | `secret.sudo` → SUDO |
| `lore.pixel-dust` | Pixel Dust | `secret.pixel` → PIXEL |
| `lore.sunlit` | Sunlit | `secret.sunny` → SUNNY (morning/day) |
| `lore.homecoming` | Homecoming | `secret.return` → RETURN (after sleep) |
| `lore.soft-steps` | Soft Steps | `secret.soft` → SOFT ×2 |
| `lore.brave-heart` | Brave Heart | `secret.brave` → BRAVE (trust ≥ 0.2) |
| `lore.open-window` | Open Window | `secret.breeze` → BREEZE (morning/day) |
| `lore.todo-list` | Todo List | `secret.todo` → TODO |

---

## Dreams (6)

Файл: `dreams/dreams.v0.json`.  
После пробуждения ПК: сон ≥ порога **и** бросок ≤ 30% (`DreamUnlockChance`) → **одна** ещё не открытая запись с подходящим `minSleepHours`. Ресурс **dreams** копится отдельно.

| Id | Title | Мин. сон | Текст |
|----|-------|----------|-------|
| `dream.short-nap` | Short Nap | 0.5 ч | Half an hour of dark. It dreamed of a cursor blinking, then forgot why. |
| `dream.desk-rain` | Desk Rain | 2 ч | Keys fell like soft rain on wood. Somewhere, a window stayed open all night. |
| `dream.pixel-moon` | Pixel Moon | 3 ч | A square moon hung over the taskbar. The pet howled in 8-bit. |
| `dream.long-corridor` | Long Corridor | 4 ч | It walked a hallway of sleeping monitors. Each screen held a different you. |
| `dream.deep-archive` | Deep Archive | 6 ч | Under the floorboards of the OS, old saves whispered names it almost knew. |
| `dream.sunrise-buffer` | Sunrise Buffer | 8 ч | After a long night, morning arrived as a warm cache flush — gentle, complete. |

Не открывается: промах шанса / все уже открыты / сон &lt; 30 мин / DND не мешает снам ПК (это отдельный канал от секретов).

---

## Secrets (45)

Файлы: `secrets/secrets.v0.json` (16) + `v1` (16) + `v2` (13).  
Album → Secrets (+ Lore от наград). Одноразовые.

| | Правило |
|--|---------|
| Как | Печать физ. VK A–Z/0–9 (слово / ритуал) |
| Не матчится | DND / quiet fullscreen / sleep питомца / secrets выкл в Settings |
| Последовательности | Физические клавиши (QWERTY). Часть v0 — альтернативы ЙЦУКЕН в `note` JSON |

Виды (`kind`):

| kind | Смысл |
|------|--------|
| `keys` | Последовательность в ring |
| `contextual` | + фаза / after-sleep |
| `ritual` | Слово `repeatCount` раз подряд (по умолч. 3) |
| `joke` | Как keys; тематика «айти-шутка» |

`rx` = `reward.reactionId` → behavior в `pet.meta.json`.

### secrets.v0

| Id | Name | Kind | Ввод | Условие | Награда |
|----|------|------|------|---------|---------|
| `secret.hungry` | Hungry | keys | HUNGRY (голод≈UJKJL; голодный≈UJKJLYSQ) | — | lore.first-word, rx secret.hungry |
| `secret.walk` | Walk | keys | WALK (гулять≈DFKL) | — | coins 2, rx secret.hungry |
| `secret.sleep` | Sleep | keys | SLEEP | — | rx secret.strange |
| `secret.hello` | Hello | keys | HELLO (привет≈RUDDJ) | — | rx secret.hungry |
| `secret.pet` | Pet | keys | PET | — | coins 1, rx secret.hungry |
| `secret.deskpet` | DeskPet | keys | DESKPET | — | coins 3, rx secret.ritual |
| `secret.friend` | Friend | keys | FRIEND | trust ≥ 0.15 | rx secret.hungry |
| `secret.moon` | Moon | contextual | MOON | phase night | lore.night-watch, rx secret.night |
| `secret.star` | Star | contextual | STAR | phase evening/night | coins 2, rx secret.night |
| `secret.awake` | Awake | contextual | AWAKE | after sleep | lore.after-sleep, rx secret.strange |
| `secret.dawn` | Dawn | contextual | DAWN | phase morning | rx secret.hungry |
| `secret.tap` | Tap Ritual | ritual | TAP ×3 | — | lore.ritual-path, rx secret.ritual |
| `secret.wow` | Wow Ritual | ritual | WOW ×3 | — | coins 4, rx secret.ritual |
| `secret.sudo` | Sudo | joke | SUDO | — | lore.joke-book, rx secret.joke |
| `secret.format` | Format | joke | FORMAT | — | rx secret.joke |
| `secret.rmrf` | Rm Rf | joke | RMRF | — | coins 1, rx secret.joke |

### secrets.v1

| Id | Name | Kind | Ввод | Условие | Награда |
|----|------|------|------|---------|---------|
| `secret.coffee` | Coffee | keys | COFFEE | — | coins 1, rx secret.hungry |
| `secret.snack` | Snack | keys | SNACK | — | rx secret.hungry |
| `secret.quiet` | Quiet | keys | QUIET | — | rx secret.strange |
| `secret.focus` | Focus | keys | FOCUS | trust ≥ 0.1 | coins 2, rx secret.hungry |
| `secret.pixel` | Pixel | keys | PIXEL | — | lore.pixel-dust, rx secret.ritual |
| `secret.desk` | Desk | keys | DESK | — | rx secret.hungry |
| `secret.sunny` | Sunny | contextual | SUNNY | phase morning/day | lore.sunlit, rx secret.hungry |
| `secret.dusk` | Dusk | contextual | DUSK | phase evening | coins 2, rx secret.night |
| `secret.yawn` | Yawn | contextual | YAWN | phase night | rx secret.night |
| `secret.return` | Return | contextual | RETURN | after sleep | lore.homecoming, coins 3, rx secret.strange |
| `secret.pat` | Pat Ritual | ritual | PAT ×3 | — | coins 2, rx secret.ritual |
| `secret.soft` | Soft Ritual | ritual | SOFT ×2 | — | lore.soft-steps, rx secret.ritual |
| `secret.bug` | Bug | joke | BUG | — | rx secret.joke |
| `secret.null` | Null | joke | NULL | — | coins 1, rx secret.joke |
| `secret.stack` | Stack | joke | STACK | — | rx secret.joke |
| `secret.trust` | Trust | keys | TRUST | trust ≥ 0.25 | coins 3, rx secret.hungry |

### secrets.v2

| Id | Name | Kind | Ввод | Условие | Награда |
|----|------|------|------|---------|---------|
| `secret.home` | Home | keys | HOME | — | coins 1, rx secret.hungry |
| `secret.warm` | Warm | keys | WARM | — | rx secret.hungry |
| `secret.rest` | Rest | keys | REST | — | rx secret.strange |
| `secret.brave` | Brave | keys | BRAVE | trust ≥ 0.2 | lore.brave-heart, coins 2, rx secret.hungry |
| `secret.glow` | Glow | contextual | GLOW | phase evening/night | coins 2, rx secret.night |
| `secret.breeze` | Breeze | contextual | BREEZE | phase morning/day | lore.open-window, rx secret.hungry |
| `secret.again` | Again | contextual | AGAIN | after sleep | coins 2, rx secret.strange |
| `secret.hop` | Hop Ritual | ritual | HOP ×3 | — | coins 2, rx secret.ritual |
| `secret.ping` | Ping Ritual | ritual | PING ×2 | — | rx secret.ritual |
| `secret.todo` | Todo | joke | TODO | — | lore.todo-list, rx secret.joke |
| `secret.lgtm` | Lgtm | joke | LGTM | — | coins 1, rx secret.joke |
| `secret.ship` | Ship | joke | SHIP | — | rx secret.joke |
| `secret.kind` | Kind | keys | KIND | trust ≥ 0.3 | coins 3, rx secret.hungry |

---

## Behaviors / clips (`sprites/pet.meta.json`)

Не «добываются» — маппинг id → клип / overlay / приоритет FSM. Контентные реакции секретов ссылаются сюда через `reactionId`.

### Clips

| Id | Folder | Заметки |
|----|--------|---------|
| `idle` | idle | loop |
| `eating` | eating | once |
| `drinking` | drinking | once |
| `stroke` | stroke | once |
| `happy` | idle | loop + overlay hearts (placeholder) |

### Behaviors (логика → визуал)

| Id | Когда (кратко) | Clip / overlay |
|----|----------------|----------------|
| `idle` / `bored` / `sleep` / `asking` | база FSM / просьба / сон | idle ± sleepZ / ask |
| `happy` / `stroke` / `eating` / `drinking` | забота / pet | соответствующие клипы |
| `missed_you` | после долгого отсутствия | happy + hearts |
| `phase.morning` / `evening` / `night` | смена фазы суток | happy / sleepZ |
| `style.click_chaos` | стиль ввода | happy + hearts |
| `secret.hungry` / `strange` / `joke` / `ritual` / `night` | награды секретов | happy/idle + hearts/ask/sleepZ |

---

## Цепочки Corner (шпаргалка)

```
Wooden bowl ──bp──► Upgrade bowl ──► Ceramic bowl ──unlock──► eating.two (30%, +0.05 hunger)
Squeaky mouse ──► Pixel cap (+ bp.toy.fancy)
              └──bp──► Fancy toy set ──► Crafted scarf  (съедает ball+mouse)
Desk plant ──► Leaf crown (+ bp.dream.catcher)
           └──bp──► Dream catcher ──► Dream ribbon
Soft pillow (shop) ──► Dream ribbon
Pillow nest (craft, без bp) ──► Soft pillow (предмет; косметику не даёт)
```

Trust 0.25…0.90 → десять «trust-косметик» без магазина.
