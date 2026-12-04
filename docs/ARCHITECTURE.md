# DeskPet — архитектура и контракты

Целевой стек: **.NET 10** (`net10.0-windows`), **C# + WPF**, модульный монолит.

Порядок продукта (см. `GAME_DESIGN.md`): уют → секретки → idle-RPG.  
Инженерный чеклист: `CSHARP_CHECKLIST.md`.

---

## 1. Принципы

1. **Core без UI и WinAPI** — симуляция, секретки, формулы, save-модели тестируются юнит-тестами.
2. **Три тика** — input (hot path) / simulation (редкий) / render (10–12 FPS).
3. **Контент как данные** — секреты, косметика, фазы суток в JSON; логика матчера стабильна.
4. **Ports & adapters** — Infrastructure реализует часы, хуки, диск, power; Core зависит только от абстракций.
5. **Оптимизация idle** — минимум аллокаций на keydown, капы событий, suspend UI в fullscreen/DND.

---

## 2. Паттерны

Не «учебник GoF на всём подряд», а небольшой набор стилей, которые уже заложены в контракты.

| Паттерн / стиль | Где у нас | Зачем |
|-----------------|-----------|--------|
| **Ports & Adapters (Hexagonal)** | `Core` ← порты; `Infrastructure` / `App` → адаптеры | UI и WinAPI не протекают в симуляцию; тесты без хуков |
| **Facade** | `IPetSession` | одна точка входа для shell (start/stop/DND/interact) |
| **Dependency Injection** | `AddDeskPetCore()`, `IHost` | замена clock/save/hooks без переписывания Core |
| **Observer / domain events** | `SnapshotChanged`, `EventsCommitted`, `IPetEvent` | UI и сейв реагируют на факты, не на внутренности тика |
| **Strategy / content-driven** | `SecretDefinition` + JSON в `DeskPet.Content` | новый секрет = данные, не новый `if` в коде |
| **Memento / snapshot** | `PetSnapshot` (UI), `PetSaveData` (диск) | иммутабельный срез; atomic save |
| **Tick / game loop (лёгкий)** | input → sim → render | hot path отдельно от редкой симуляции и 10–12 FPS |

### Состояние питомца (priority-slot FSM) — канон расширяемости

**Анти-паттерн (убрали):** закрытый `PetVisualState` enum + `switch` в симуляции/аниматоре.  
**Канон:** string ids + данные + priority slot (то, чем заменили Visual enum).

Не классический GoF State с классами `SleepingState` / `AskingState`. Вместо этого:

- **Base behavior** — `Idle` / `Bored` / `Sleep` / `Asking` (из needs, сна, промпта; узкий внутренний `BaseBehavior`)
- **Reaction slot** — одна активная реакция (`ActiveReaction`: eating / happy / secret.*) с `ClipId`, priority, `UntilUtc`
- **Snapshot** отдаёт `PetBehaviorRef(Id, ClipId)` для UI/аниматора

Ортогонально:

- `IsQuiet` / DND / fullscreen — политика «не мешать» (промпты, opacity), **не** Behavior
- `DayPhase` — замкнутая ось суток; **эффекты** — `PhaseAmbience` table, не `switch` на поведение

```text
Needs + сон/промпт + ActiveReaction  →  PetBehaviorRef (Id + ClipId)
Quiet / Phase                         →  отдельные оси snapshot
```

Разные `ReactSecret` = разные `BehaviorId`/`ClipId` через `TriggerReaction`, без новых enum-значений.

#### Правило: content / strategy table вместо enum+switch

| Плохо | Хорошо |
|-------|--------|
| `enum PetVisualState` + `ResolveVisual` switch | `PetBehaviorRef` + content behaviors |
| `enum InputStyleHint` + `if (hint == …)` | `InputStyleCatalog` (rules → id → effect) |
| `switch (phase)` с логикой симуляции | `PhaseAmbience.For(phase)` profile row |
| `switch (overlay)` в UI | map id → painter |

**Enum допустим** только для замкнутых осей протокола/мира (`DayPhase`, `PowerSignalKind`, `ClickKind`), не для растущего продуктового поведения.

Hot path: classify/apply O(1)/O(small n), без Reflection и без аллокаций на keydown.

Полноценные классы-состояния — только если ветвления в `Tick` раздуются дальше.

См. также `.cursor/rules/extensible-behavior.mdc`.

### Сознательно не используем (пока)

- тяжёлый **ECS**
- **CQRS** / event sourcing
- микросервисы / out-of-process плагины
- плагинная система на Reflection

---

## 3. Стек

| Слой | Выбор | Заметки |
|------|--------|---------|
| Runtime | **.NET 10** | `net10.0-windows`; LTS-цикл 10.x |
| UI | WPF (`UseWPF`) | прозрачный topmost overlay, tray |
| Composition | `Microsoft.Extensions.Hosting` + DI | один `Host`, hosted services |
| JSON | `System.Text.Json` | source-gen опционально позже |
| Логи | Serilog → `%AppData%/DeskPet/logs` | без кейлогов |
| Тесты | xUnit | `DeskPet.Core.Tests` |

**Не в v0.1:** MonoGame/Unity, WinUI 3, сеть, аккаунты.

Target TFM везде, где нужен Windows API / WPF: `net10.0-windows`.  
`DeskPet.Core` — `net10.0` (без Windows-зависимостей), чтобы тесты и логика были чистыми.

---

## 4. Слои решения

```
DeskPet.App              → WPF shell, Host, tray, overlay, ViewModels
DeskPet.Core             → simulation, secrets, domain events, save models
DeskPet.Infrastructure   → hooks, power, file save, clock, fullscreen, autostart
DeskPet.Content          → JSON контент + мета спрайтов (Content copied to output)
DeskPet.Core.Tests       → юнит-тесты Core
```

Зависимости:

```
App ──────────► Core
App ──────────► Infrastructure
Infrastructure ► Core
Content        (нет кода / только assets; App ссылается для copy)
Tests ────────► Core
```

`Core` **никогда** не ссылается на `App` или `Infrastructure`.

---

## 5. Потоки времени

| Цикл | Частота | Кто | Что делает |
|------|---------|-----|------------|
| Input | на событие OS | Infrastructure → `IActivityIngress` | счётчики, ring buffer, anti-spam |
| Sim | ~1–5 с | `IPetSimulation.Tick` | needs, trust, просьбы, caps |
| Render | ~10–12 FPS | App animator | кадр спрайта, пузырь |
| Save | debounce / sleep / exit | Infrastructure | atomic JSON |

UI читает только **immutable snapshot** (`PetSnapshot`) и подписывается на **domain events**.

---

## 6. Контракты Core

Ниже — канонические интерфейсы и типы. Исходники-скелет: `src/DeskPet.Core/`.

### 6.1 Сессия и симуляция

Взаимодействия — **string action ids** (`PetActionIds`), не enum. Care-действия — контент: `care/care.v0.json` → `CareActionDefinition` + `IContentCatalog.TryGetCareAction` (ask-правила с `clickCost`, `reactionId` / **`reactionPool`**, fallback — `BuiltInCareActions`).

**Варианты еды/воды (контент, без enum):**
- `reactionPool[]`: `{ id, weight, requiresOwnedItemId?, hungerBonus?, moodBonus?, … }`
- locked entry (нет owned item) отфильтровывается; без unlock — только базовый `reactionId` / открытые веса
- пример: `eating.two` требует `item.bowl.ceramic`, weight 30, `hungerBonus` 0.05
- новый «вид еды» = PNG + clip/behavior в `pet.meta.json` + строка pool (и опционально shop item)

Pet → `stroke`; feed → pool/`eating`; water → `drinking`. Preview для арта: `IPetSession.PreviewAnimation` (трей → Test animations, только в Debug).

```csharp
namespace DeskPet.Core.Abstractions;

public interface IPetSession
{
    PetSnapshot Snapshot { get; }
    bool IsStarted { get; }

    void Start(PetSaveData? loaded);
    void Stop();
    PetSaveData CaptureSave();

    void SetDoNotDisturb(bool enabled);
    void UpdateSettings(SettingsSave settings);
    void Interact(string actionId);
    void ApplyPresence(in PresenceSignal signal);
    void CommitTick(in SimTickContext context);
    void UpdateWindow(WindowSave window);
    PetBehaviorRef PeekBehavior(DateTimeOffset utcNow);

    event Action<PetSnapshot>? SnapshotChanged;
    event Action<IReadOnlyList<IPetEvent>>? EventsCommitted;
}

public interface IPetSimulation
{
    PetSnapshot Snapshot { get; }

    /// <summary>Load save. Returns wake/economy events that occurred during load (e.g. offline sleep wake).</summary>
    IReadOnlyList<IPetEvent> Load(PetSaveData data);
    PetSaveData CaptureSave();

    SimTickResult Tick(in SimTickContext context);

    IReadOnlyList<IPetEvent> ApplyPresence(in PresenceSignal signal);
    IReadOnlyList<IPetEvent> Interact(string actionId);
    void TriggerReaction(string behaviorId, string clipId, TimeSpan duration, int priority = BehaviorPriorities.Secret);
    void SetDoNotDisturb(bool enabled);
    void UpdateSettings(SettingsSave settings);
    void UpdateWindow(WindowSave window);
    PetBehaviorRef PeekBehavior(DateTimeOffset utcNow);
}

public readonly record struct SimTickContext(
    DateTimeOffset UtcNow,
    DateTimeOffset LocalNow,
    TimeSpan Delta,
    ActivitySample ActivitySinceLastTick,
    bool IsFullscreenQuiet);

public readonly record struct SimTickResult(
    PetSnapshot Snapshot,
    IReadOnlyList<IPetEvent> Events);

// DeskPet.Core.Actions
public static class PetActionIds
{
    public const string Pet = "pet";
    public const string Feed = "feed";
    public const string Water = "water";
    public const string DismissPrompt = "dismiss_prompt";
    public const string Unequip = "unequip";

    public const string BuyPrefix = "buy.";
    public const string CraftPrefix = "craft.";
    public const string EquipPrefix = "equip.";

    public static string Buy(string shopItemId) => BuyPrefix + shopItemId;
    public static string Craft(string recipeId) => CraftPrefix + recipeId;
    public static string Equip(string cosmeticId) => EquipPrefix + cosmeticId;
    public static bool TryStrip(string actionId, string prefix, out string id);
}
```

### 6.2 Вход активности (port)

```csharp
namespace DeskPet.Core.Abstractions;

// Core принимает уже нормализованную активность, не raw WM_*.
public interface IActivityIngress
{
    void OnClick(DateTimeOffset utcTimestamp);
    void OnKey(KeySignal key, DateTimeOffset utcTimestamp);
    ActivitySample SampleAndReset();
}

// Только VK; A–Z/0–9 попадают в secret ring в ActivityIngress.
public readonly record struct KeySignal(int VirtualKey);

public readonly record struct ActivityDelta(
    int Clicks,
    int Keys);

public readonly record struct ActivitySample(
    int Clicks,
    int Keys,
    bool WasAfk,
    TimeSpan IdleBeforeSample,
    byte[]? SecretKeys = null, // RAM ring of VK codes; null если пусто
    string StyleId = "neutral"); // InputStyleCatalog id — не enum
```

`ActivitySample.StyleId` заполняет `InputStyleCatalog.Classify` (rules table → id). Apply в sim — `TryGetEffect(id)` (mood / reaction / cooldown). Новый стиль = строка в каталоге, не новое enum-значение.

### 6.3 Presence / world

```csharp
namespace DeskPet.Core.Abstractions;

public interface IPresenceService
{
    DayPhase CurrentPhase(DateTimeOffset localNow);
}

// Power-сигналы ОС идут в симуляцию напрямую: IPetSimulation.ApplyPresence(in PresenceSignal),
// продюсер — PowerEventsHostedService (Infrastructure), не IPresenceService.

public enum DayPhase { Morning, Day, Evening, Night }

public enum PowerSignalKind { Sleep, Resume, Shutdown }

public readonly record struct PresenceSignal(
    PowerSignalKind Kind,
    DateTimeOffset UtcTimestamp,
    TimeSpan? SleepDuration);
```

### 6.4 Секретки

Hot path: `CompositeSecretMatcher` — один ring buffer для kinds `Keys` / `Contextual` / `Joke` / `Ritual`.  
Ritual: sequence конкатенируется `RepeatCount` раз (default 3), затем EndsWith.  
Условия: `SecretConditionGate` (phases / afterSleep / minTrust). Quiet → no match.

```csharp
namespace DeskPet.Core.Secrets;

public interface ISecretMatcher
{
    /// <summary>Push one VK. Returns true when a secret matched (ring cleared).</summary>
    bool TryPushKey(byte virtualKey, in SecretMatchContext context, out SecretMatch match);
}

public readonly record struct SecretMatchContext(
    DateTimeOffset LocalNow,
    DayPhase Phase,
    bool JustWokeFromSleep,
    float Trust,
    bool IsQuiet); // DND || fullscreen quiet

public sealed record SecretMatch(string SecretId);
```

Контент секрета (data, не код):

```csharp
public sealed record SecretDefinition(
    string Id,
    string DisplayName,
    IReadOnlyList<IReadOnlyList<byte>> Sequences, // physical VK sequences
    SecretKind Kind,
    SecretConditions Conditions,
    SecretReward Reward);

public enum SecretKind { Keys, Ritual, Contextual, Joke }

public sealed record SecretConditions(
    DayPhase[]? Phases,
    bool? RequiresAfterSleep,
    float? MinTrust,
    int? RepeatCount); // ritual only

public sealed record SecretReward(
    string? LoreId,
    string? CosmeticId,
    string? ResourceId,
    int? Coins,                // без ResourceId → ресурс "coins"
    string? ReactionId,
    string? ClipId,
    double? ReactionDurationSec,
    string? BlueprintId = null);
```

JSON: `"sequences": [["H","U","N","G","R","Y"], ["U","J","K","J","L"]]` — QWERTY-позиции (голод на ЙЦУКЕН = UJKJL).  
Lore: `lore/lore*.json` → `LoreDefinition` + `IContentCatalog.TryGetLore`.  
Discoveries: `ProgressSave.SecretDiscoveries` / `LoreDiscoveries` (save v3) + derived id lists.

### 6.5 Persistence / content ports

```csharp
namespace DeskPet.Core.Abstractions;

public interface ISaveStore
{
    Task<PetSaveData?> LoadAsync(CancellationToken ct = default);
    Task SaveAsync(PetSaveData data, CancellationToken ct = default);
}

public interface IAppClock
{
    DateTimeOffset UtcNow { get; }
    DateTimeOffset LocalNow { get; }
}

// Единый content model: secrets + cosmetics + lore + dreams + shop/craft + sprite clips/behaviors
public interface IContentCatalog
{
    IReadOnlyList<SecretDefinition> Secrets { get; }
    IReadOnlyList<CosmeticDefinition> Cosmetics { get; }
    IReadOnlyList<LoreDefinition> Lore { get; }
    IReadOnlyList<DreamDefinition> Dreams { get; }
    IReadOnlyList<ShopItemDefinition> ShopItems { get; }
    IReadOnlyList<CraftRecipeDefinition> CraftRecipes { get; }
    IReadOnlyList<CareActionDefinition> CareActions { get; }

    int FrameWidth { get; }
    int FrameHeight { get; }
    double PixelScale { get; }
    double Fps { get; }
    string SpritesRoot { get; }

    bool TryGetBehavior(string behaviorId, out BehaviorContent behavior);
    bool TryGetClip(string clipId, out ClipContent clip);
    bool TryGetCosmetic(string cosmeticId, out CosmeticDefinition cosmetic);
    bool TryGetLore(string loreId, out LoreDefinition lore);
    bool TryGetDream(string dreamId, out DreamDefinition dream);
    bool TryGetSecret(string secretId, out SecretDefinition secret);
    bool TryGetShopItem(string itemId, out ShopItemDefinition item);
    bool TryGetCraftRecipe(string recipeId, out CraftRecipeDefinition recipe);
    bool TryGetCareAction(string actionId, out CareActionDefinition action);
    IReadOnlyCollection<string> AllClipIds { get; }
    IReadOnlyCollection<string> AllBehaviorIds { get; }
}

public readonly record struct BehaviorContent(
    string Id, string ClipId, int Priority, TimeSpan? Duration, int Stride, string? Overlay);

public readonly record struct ClipContent(
    string Id, string Folder, bool Loop, int Stride, string? Overlay, int FrameCount = 0);
```

Контент (`DeskPet.Content/`): `sprites/pet.meta.json`, `secrets/secrets.v0–v2.json`, `lore/lore.v0–v2.json`, `dreams/dreams.v0.json`, `shop/shop.v0.json` + `shop/craft.v0.json`, `cosmetics/cosmetics.v0.json`, `care/care.v0.json`. Версионные файлы одного вида мерджатся загрузчиком (все `*.json` с префиксом, отсортированные).  
Каталог контента (спойлеры — care variants, shop/craft, cosmetics, lore, сны, секреты): [`CONTENT_CATALOG.md`](CONTENT_CATALOG.md).  
Загрузчик: `JsonFileContentCatalog` — fail-fast валидация ссылок (`behavior → clip`, `secret → lore/cosmetic/reaction`, `shop ↔ craft ↔ blueprint ↔ cosmetic`, `care.reactionPool → behavior` + `requiresOwnedItemId → shop item`).  
Инвентарь арта (есть / backlog): `docs/ANIMATIONS.md`.

Косметика: 14 предметов (`cosmetics.v0.json`), выдача через магазин (`grantsCosmeticId`), крафт (`resultCosmeticId`) и секреты (`reward.cosmeticId`); overlay-глиф из meta; первая unlocked косметика auto-equip'ится.

Care meal variants: unlock через **owned shop item** (сейчас Ceramic bowl → `eating.two`); не отдельное save-поле.

---

## 7. Снимок состояния и domain events

### 7.1 Snapshot (для UI)

```csharp
namespace DeskPet.Core.Model;

public sealed record PetSnapshot(
    string PetId,
    string DisplayName,
    PetBehaviorRef Behavior,
    PetNeeds Needs,
    DayPhase Phase,
    bool IsSleeping,
    bool DoNotDisturb,
    bool IsQuiet,
    bool SoundEnabled,
    PetPrompt? ActivePrompt,
    string? EquippedCosmeticId,
    string? CosmeticOverlay,
    IReadOnlyDictionary<string, int> Resources,
    DateTimeOffset LastTickUtc);

// Шкала зафиксирована: 0..1 (PetNeedLimits.Min/Max), 1 = сыт/доволен/бодр/напоен/полное доверие
public sealed record PetNeeds(
    float Hunger,
    float Mood,
    float Energy,
    float Thirst,
    float Trust);

// DeskPet.Core.Behavior
public readonly record struct PetBehaviorRef(string Id, string ClipId);

public sealed record PetPrompt(
    string ActionId,
    int RemainingClicks,
    string MessageKey);
```

### 7.2 Events

Все события — маркеры через `IPetEvent`. App рендерит реакции; Save копит флаги.

```csharp
namespace DeskPet.Core.Events;

public interface IPetEvent
{
    DateTimeOffset UtcTimestamp { get; }
}

public sealed record PetAskedForCare(string ActionId, string MessageKey, DateTimeOffset UtcTimestamp) : IPetEvent;
public sealed record PetPromptDismissed(string ActionId, DateTimeOffset UtcTimestamp) : IPetEvent;
public sealed record PetTrustChanged(float OldTrust, float NewTrust, DateTimeOffset UtcTimestamp) : IPetEvent;
public sealed record PetPhaseChanged(DayPhase Phase, string ToastKey, DateTimeOffset UtcTimestamp) : IPetEvent;
public sealed record PetWokeFromSleep(TimeSpan Slept, string ReactionKey, DateTimeOffset UtcTimestamp) : IPetEvent;
public sealed record PetEnteredAfk(TimeSpan Idle, DateTimeOffset UtcTimestamp) : IPetEvent;
public sealed record PetLeftAfk(TimeSpan Idle, string? ReactionKey, DateTimeOffset UtcTimestamp) : IPetEvent;
public sealed record SecretUnlocked(string SecretId, DateTimeOffset UtcTimestamp) : IPetEvent;
public sealed record LoreUnlocked(string LoreId, DateTimeOffset UtcTimestamp) : IPetEvent;
public sealed record DreamUnlocked(string DreamId, DateTimeOffset UtcTimestamp) : IPetEvent;
public sealed record CosmeticUnlocked(string CosmeticId, DateTimeOffset UtcTimestamp) : IPetEvent;
public sealed record ResourceGained(string ResourceId, int Amount, DateTimeOffset UtcTimestamp) : IPetEvent;
public sealed record ResourceSpent(string ResourceId, int Amount, DateTimeOffset UtcTimestamp) : IPetEvent;
public sealed record ItemPurchased(string ItemId, DateTimeOffset UtcTimestamp) : IPetEvent;
public sealed record ItemCrafted(string RecipeId, string? ResultOwnedId, DateTimeOffset UtcTimestamp) : IPetEvent;
public sealed record BlueprintUnlocked(string BlueprintId, DateTimeOffset UtcTimestamp) : IPetEvent;
public sealed record CosmeticEquipped(string? CosmeticId, DateTimeOffset UtcTimestamp) : IPetEvent;
```

Правило: события **иммутабельны**, без сырого текста клавиатуры.

---

## 8. Save schema

Файл: `%AppData%/DeskPet/save.json`  
Запись: temp + `File.Replace` (atomic).  
Миграции: `SaveVersion` → пайплайн в Core (`ISaveMigrator`).

### 8.1 Каноническая модель (v8)

```csharp
namespace DeskPet.Core.Persistence;

public static class PetSaveVersions
{
    public const int Current = 10;
}

public sealed record DiscoveryEntry(string Id, DateTimeOffset DiscoveredAtUtc);

public sealed record ActivityStatsSave
{
    public string DayLocal { get; init; } = "";   // yyyy-MM-dd
    public string MonthLocal { get; init; } = ""; // yyyy-MM
    public long DayClicks { get; init; }
    public long DayKeys { get; init; }
    public long DayWords { get; init; }
    public long MonthClicks { get; init; }
    public long MonthKeys { get; init; }
    public long MonthWords { get; init; }
    public long LifetimeClicks { get; init; }
    public long LifetimeKeys { get; init; }
    public long LifetimeWords { get; init; }
}

public sealed record ProgressSave
{
    public long LifetimeClicks { get; init; } // legacy (≤v6); only read by 6→7 migration
    public long LifetimeKeys { get; init; }
    public ActivityStatsSave Activity { get; init; } = new();
    public double HourlyClickBudgetUsed { get; init; }
    public double HourlyResourceBudgetUsed { get; init; }
    public DateTimeOffset HourlyBudgetUtcHour { get; init; }
    public List<string> DiscoveredSecretIds { get; init; } = [];
    public List<string> UnlockedCosmeticIds { get; init; } = [];
    public List<string> UnlockedLoreIds { get; init; } = [];
    public List<string> OwnedItemIds { get; init; } = [];
    public List<string> UnlockedBlueprintIds { get; init; } = [];
    public List<DiscoveryEntry> SecretDiscoveries { get; init; } = [];
    public List<DiscoveryEntry> LoreDiscoveries { get; init; } = [];
    public List<DiscoveryEntry> DreamDiscoveries { get; init; } = [];
    public List<string> UnlockedDreamIds { get; init; } = [];
    public Dictionary<string, int> Resources { get; init; } = new(StringComparer.OrdinalIgnoreCase);
    public string? EquippedCosmeticId { get; init; }
}
```

`SettingsSave` (v5+): `DoNotDisturb`, `AutoDndOnFullscreen` (default true), `SoundEnabled`, `Autostart`, `AccumulateActivityInDnd` (default true), `ToggleVisibilityHotkeyEnabled` (default true), `OnboardingCompleted`.  
v9+: `QuietHoursEnabled`, `QuietHoursStartHour` (default 22), `QuietHoursEndHour` (default 8), `QuietOpacity` (default 0.55).  
v10+: `SecretsEnabled` (default true). Сериализация JSON — camelCase.  
`IsQuiet` = manual DND **или** fullscreen quiet **или** scheduled quiet hours (local).  
Secret matching runs only when `SecretsEnabled` and not Quiet/sleep.

Миграция `1 → 2`: `(Left, Top) == (0, 0)` → `null` (unset).  
Миграция `2 → 3`: id-списки → `SecretDiscoveries` / `LoreDiscoveries` (stamp = `SavedAtUtc`).  
Миграция `3 → 4`: `OwnedItemIds` / `UnlockedBlueprintIds` / `HourlyResourceBudgetUsed` (idle-lite).  
Миграция `4 → 5`: `ToggleVisibilityHotkeyEnabled` / `OnboardingCompleted` (дефолты `SettingsSave`).  
Миграция `5 → 6`: `DreamDiscoveries` / `UnlockedDreamIds` (dreams journal).  
Миграция `6 → 7`: `Activity` (day/month/lifetime clicks·keys·words); lifetime seeded from legacy `LifetimeClicks`/`LifetimeKeys` (дальше legacy-поля не пишутся — только `Activity`).  
Миграция `7 → 8`: `Needs.Thirst` (default 0.7; water ask/boost отделены от Mood).  
Миграция `8 → 9`: quiet hours + `QuietOpacity` (defaults on `SettingsSave`).  
Миграция `9 → 10`: `SecretsEnabled` (default true).

### 8.2 Пример JSON

```json
{
  "saveVersion": 10,
  "petId": "default",
  "displayName": "Pixel",
  "savedAtUtc": "2026-08-02T09:00:00Z",
  "needs": {
    "hunger": 0.72,
    "mood": 0.81,
    "energy": 0.44,
    "thirst": 0.70,
    "trust": 0.18
  },
  "presence": {
    "lastTickUtc": "2026-08-02T09:00:00Z",
    "sleepStartedUtc": null,
    "lastWakeUtc": "2026-08-02T07:10:00Z",
    "sessionUptimeSeconds": 3200
  },
  "window": {
    "left": 1600,
    "top": 900,
    "monitorDeviceName": "\\\\.\\DISPLAY1",
    "isVisible": true
  },
  "settings": {
    "doNotDisturb": false,
    "autoDndOnFullscreen": true,
    "soundEnabled": false,
    "autostart": false,
    "accumulateActivityInDnd": true,
    "toggleVisibilityHotkeyEnabled": true,
    "onboardingCompleted": true
  },
  "progress": {
    "lifetimeClicks": 12040,
    "lifetimeKeys": 88211,
    "hourlyClickBudgetUsed": 120,
    "hourlyResourceBudgetUsed": 60,
    "hourlyBudgetUtcHour": "2026-08-02T09:00:00Z",
    "discoveredSecretIds": ["secret.hungry"],
    "unlockedCosmeticIds": [],
    "unlockedLoreIds": ["lore.first-word"],
    "ownedItemIds": ["item.bowl.wood"],
    "unlockedBlueprintIds": [],
    "secretDiscoveries": [
      { "id": "secret.hungry", "discoveredAtUtc": "2026-07-30T18:22:00Z" }
    ],
    "loreDiscoveries": [
      { "id": "lore.first-word", "discoveredAtUtc": "2026-07-30T18:22:05Z" }
    ],
    "dreamDiscoveries": [],
    "unlockedDreamIds": [],
    "resources": { "coins": 42, "care": 3, "dreams": 0 },
    "equippedCosmeticId": null
  }
}
```

**Запрещено в save/логах:** сырой текст печати, полный keylog, буфер секреток.

---

## 9. Скелет решения

.NET 10 CLI по умолчанию создаёт **`DeskPet.slnx`** (XML solution). Классический `.sln` не обязателен.

```
DeskPet/
  DeskPet.slnx
  docs/
    GAME_DESIGN.md
    CSHARP_CHECKLIST.md
    ARCHITECTURE.md
  src/
    DeskPet.App/                 # net10.0-windows, WPF, WinExe
    DeskPet.Core/                # net10.0 — контракты + sim stubs
    DeskPet.Infrastructure/      # net10.0-windows — save, clock, DI
    DeskPet.Content/             # secrets JSON + sprites
  tests/
    DeskPet.Core.Tests/
```

### 9.1 Host wiring (App)

Регистрация собрана в `DeskPet.Infrastructure.Hosting.ServiceCollectionExtensions.AddDeskPetCore()`:

```csharp
Host.CreateDefaultBuilder()
    .ConfigureServices(services => services.AddDeskPetCore())
    .Build();
```

Hosted services: `SimulationHostedService` (sim tick + autosave + fullscreen-опрос), `InputHooksHostedService` (LL-хуки), `PowerEventsHostedService` (Suspend/Resume/SessionEnding → `ApplyPresence` + сейв).  
Fullscreen — **не** hosted service: `FullscreenDetector` — singleton, опрашивается из sim-тика (~2 с).  
App singletons: overlay, tray, `PetEventPresenter` (toast + telemetry на `EventsCommitted`).

---

## 10. Карта на roadmap

| Версия | Контракты / статус |
|--------|-------------------|
| **v0.1** | сессия, sim, activity, presence, DND/quiet, PNG animator, save, tray, click-through, render pause — **готово** |
| **v0.3** | Trust growth, input-style catalog, phase ambience, missed-you, cosmetics JSON, `ISoundService` gate — **готово** |
| **v0.5** | CompositeSecretMatcher (keys/ritual/contextual/joke), lore catalog, album UI, save v3 discoveries, 16 secrets — **готово** |
| **v0.8** | coins/care/dreams, shop+craft JSON, Corner UI, Trust coin drip, cosmetics×14, save v4 owned/blueprints — **готово** |
| **v1.0** (текущий продукт) | settings, autostart, hotkey, onboarding, album tabs, dreams journal, secrets×45, corner collection, multimonitor, save v10 — **готово** |
| v1+ | Godot/Unity consumer того же save; PNG art polish |

---

## 11. Privacy (контракт поведения)

1. Глобальные хуки считают факты ввода и (для секретов) короткий RAM-буфер символов.
2. На диск не пишется содержимое буфера и не пишется keylog.
3. В логах — только техника: tick, save, hook attach/detach, exceptions, смена fullscreen-режима (включая **класс foreground-окна**) и имена доменных событий с id (`secret.*`, `lore.*` и т.п.). Содержимое ввода и ring-буфер не логируются.
4. Пользователь может отключить автостарт; DND не обязан останавливать подсчёт (настройка `AccumulateActivityInDnd`).
