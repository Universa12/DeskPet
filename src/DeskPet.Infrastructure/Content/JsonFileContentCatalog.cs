using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using DeskPet.Core.Abstractions;
using DeskPet.Core.Behavior;
using DeskPet.Core.Care;
using DeskPet.Core.Cosmetics;
using DeskPet.Core.Lore;
using DeskPet.Core.Secrets;
using DeskPet.Core.Shop;
using DeskPet.Core.Simulation;

namespace DeskPet.Infrastructure.Content;

public sealed class JsonFileContentCatalog : IContentCatalog
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    private readonly Dictionary<string, BehaviorContent> _behaviors;
    private readonly Dictionary<string, ClipContent> _clips;
    private readonly Dictionary<string, CosmeticDefinition> _cosmetics;
    private readonly Dictionary<string, LoreDefinition> _lore;
    private readonly Dictionary<string, DreamDefinition> _dreams;
    private readonly Dictionary<string, SecretDefinition> _secrets;
    private readonly Dictionary<string, ShopItemDefinition> _shopItems;
    private readonly Dictionary<string, CraftRecipeDefinition> _craftRecipes;
    private readonly Dictionary<string, CareActionDefinition> _careActions;

    public IReadOnlyList<SecretDefinition> Secrets { get; }
    public IReadOnlyList<CosmeticDefinition> Cosmetics { get; }
    public IReadOnlyList<LoreDefinition> Lore { get; }
    public IReadOnlyList<DreamDefinition> Dreams { get; }
    public IReadOnlyList<ShopItemDefinition> ShopItems { get; }
    public IReadOnlyList<CraftRecipeDefinition> CraftRecipes { get; }
    public IReadOnlyList<CareActionDefinition> CareActions { get; }
    public int FrameWidth { get; }
    public int FrameHeight { get; }
    public double PixelScale { get; }
    public double Fps { get; }
    public string SpritesRoot { get; }
    public IReadOnlyCollection<string> AllClipIds => _clips.Keys;
    public IReadOnlyCollection<string> AllBehaviorIds => _behaviors.Keys;

    public JsonFileContentCatalog(string? contentRoot = null)
    {
        var root = contentRoot ?? AppContext.BaseDirectory;
        SpritesRoot = Path.Combine(root, "sprites");
        Secrets = LoadSecrets(Path.Combine(root, "secrets"));
        _secrets = Secrets.ToDictionary(s => s.Id, StringComparer.OrdinalIgnoreCase);
        Cosmetics = LoadCosmetics(Path.Combine(root, "cosmetics"));
        _cosmetics = Cosmetics.ToDictionary(c => c.Id, StringComparer.OrdinalIgnoreCase);
        Lore = LoadLore(Path.Combine(root, "lore"));
        _lore = Lore.ToDictionary(l => l.Id, StringComparer.OrdinalIgnoreCase);
        Dreams = LoadDreams(Path.Combine(root, "dreams"));
        _dreams = Dreams.ToDictionary(d => d.Id, StringComparer.OrdinalIgnoreCase);
        ShopItems = LoadShopItems(Path.Combine(root, "shop"));
        _shopItems = ShopItems.ToDictionary(s => s.Id, StringComparer.OrdinalIgnoreCase);
        CraftRecipes = LoadCraftRecipes(Path.Combine(root, "shop"));
        _craftRecipes = CraftRecipes.ToDictionary(r => r.Id, StringComparer.OrdinalIgnoreCase);
        CareActions = LoadCareActions(Path.Combine(root, "care"));
        _careActions = CareActions.ToDictionary(a => a.Id, StringComparer.OrdinalIgnoreCase);

        var metaPath = Path.Combine(SpritesRoot, "pet.meta.json");
        var meta = File.Exists(metaPath)
            ? JsonSerializer.Deserialize<PetMetaDto>(File.ReadAllText(metaPath), JsonOptions)
            : null;

        FrameWidth = meta?.FrameWidth > 0 ? meta.FrameWidth : 32;
        FrameHeight = meta?.FrameHeight > 0 ? meta.FrameHeight : 32;
        PixelScale = meta?.PixelScale > 0 ? meta.PixelScale : 2;
        Fps = meta?.Fps > 0 ? meta.Fps : SimConstants.RenderFps;

        _clips = LoadClips(meta?.Clips);
        _behaviors = LoadBehaviors(meta?.Behaviors);
        SeedBuiltIns();
        SyncOneShotDurations();
        ValidateReferences();
    }

    public bool TryGetBehavior(string behaviorId, out BehaviorContent behavior) =>
        _behaviors.TryGetValue(behaviorId, out behavior);

    public bool TryGetClip(string clipId, out ClipContent clip) =>
        _clips.TryGetValue(clipId, out clip);

    public bool TryGetCosmetic(string cosmeticId, out CosmeticDefinition cosmetic) =>
        _cosmetics.TryGetValue(cosmeticId, out cosmetic!);

    public bool TryGetLore(string loreId, out LoreDefinition lore) =>
        _lore.TryGetValue(loreId, out lore!);

    public bool TryGetDream(string dreamId, out DreamDefinition dream) =>
        _dreams.TryGetValue(dreamId, out dream!);

    public bool TryGetSecret(string secretId, out SecretDefinition secret) =>
        _secrets.TryGetValue(secretId, out secret!);

    public bool TryGetShopItem(string itemId, out ShopItemDefinition item) =>
        _shopItems.TryGetValue(itemId, out item!);

    public bool TryGetCraftRecipe(string recipeId, out CraftRecipeDefinition recipe) =>
        _craftRecipes.TryGetValue(recipeId, out recipe!);

    public bool TryGetCareAction(string actionId, out CareActionDefinition action) =>
        _careActions.TryGetValue(actionId, out action!);

    public void ValidateReferences()
    {
        foreach (var (id, behavior) in _behaviors)
        {
            if (!_clips.ContainsKey(behavior.ClipId))
                throw new InvalidDataException(
                    $"Behavior '{id}' references missing clip '{behavior.ClipId}'.");
            if (behavior.Overlay is { } overlay && !OverlayIds.All.Contains(overlay))
                throw new InvalidDataException(
                    $"Behavior '{id}' references unknown overlay '{overlay}'.");
        }

        foreach (var (id, clip) in _clips)
        {
            if (clip.Overlay is { } overlay && !OverlayIds.All.Contains(overlay))
                throw new InvalidDataException(
                    $"Clip '{id}' references unknown overlay '{overlay}'.");
        }

        var knownBlueprints = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in ShopItems)
        {
            if (item.GrantsBlueprintId is { } bp)
                knownBlueprints.Add(bp);
        }

        foreach (var recipe in CraftRecipes)
        {
            if (recipe.ResultBlueprintId is { } bp)
                knownBlueprints.Add(bp);
        }

        foreach (var secret in Secrets)
        {
            if (secret.Reward.LoreId is { } loreId && !_lore.ContainsKey(loreId))
                throw new InvalidDataException(
                    $"Secret '{secret.Id}' references missing lore '{loreId}'.");
            if (secret.Reward.CosmeticId is { } cosmeticId && !_cosmetics.ContainsKey(cosmeticId))
                throw new InvalidDataException(
                    $"Secret '{secret.Id}' references missing cosmetic '{cosmeticId}'.");
            if (secret.Reward.ReactionId is { } reactionId && !_behaviors.ContainsKey(reactionId))
                throw new InvalidDataException(
                    $"Secret '{secret.Id}' references missing behavior '{reactionId}'.");
            if (secret.Reward.ClipId is { } rewardClipId && !_clips.ContainsKey(rewardClipId))
                throw new InvalidDataException(
                    $"Secret '{secret.Id}' references missing clip '{rewardClipId}'.");
            if (secret.Reward.BlueprintId is { } blueprintId && !knownBlueprints.Contains(blueprintId))
                throw new InvalidDataException(
                    $"Secret '{secret.Id}' grants unknown blueprint '{blueprintId}'.");
        }

        foreach (var item in ShopItems)
        {
            if (item.GrantsCosmeticId is { } cId && !_cosmetics.ContainsKey(cId))
                throw new InvalidDataException(
                    $"Shop item '{item.Id}' references missing cosmetic '{cId}'.");
        }

        foreach (var recipe in CraftRecipes)
        {
            if (recipe.ResultCosmeticId is { } cId && !_cosmetics.ContainsKey(cId))
                throw new InvalidDataException(
                    $"Craft '{recipe.Id}' references missing cosmetic '{cId}'.");
            foreach (var owned in recipe.ConsumeOwnedIds)
            {
                if (!_shopItems.ContainsKey(owned))
                    throw new InvalidDataException(
                        $"Craft '{recipe.Id}' consumes unknown item '{owned}'.");
            }

            if (recipe.ResultOwnedId is { } resultId && !_shopItems.ContainsKey(resultId))
                throw new InvalidDataException(
                    $"Craft '{recipe.Id}' produces unknown item '{resultId}'.");
        }

        foreach (var recipe in CraftRecipes)
        {
            if (recipe.RequiresBlueprintId is { } need && !knownBlueprints.Contains(need))
                throw new InvalidDataException(
                    $"Craft '{recipe.Id}' requires unknown blueprint '{need}'.");
        }

        foreach (var action in CareActions)
        {
            if (action.ReactionId is { } reactionId && !_behaviors.ContainsKey(reactionId))
                throw new InvalidDataException(
                    $"Care action '{action.Id}' references missing behavior '{reactionId}'.");

            if (action.ReactionPool is { } pool)
            {
                foreach (var entry in pool)
                {
                    if (!_behaviors.ContainsKey(entry.Id))
                        throw new InvalidDataException(
                            $"Care action '{action.Id}' reactionPool references missing behavior '{entry.Id}'.");

                    if (entry.RequiresOwnedItemId is { } ownedId && !_shopItems.ContainsKey(ownedId))
                        throw new InvalidDataException(
                            $"Care action '{action.Id}' reactionPool requires unknown shop item '{ownedId}'.");
                }
            }
        }
    }

    private static IEnumerable<(string Path, TDto Doc)> LoadJsonDocs<TDto>(string dir, string filePrefix)
    {
        if (!Directory.Exists(dir)) yield break;

        foreach (var path in Directory.GetFiles(dir, $"{filePrefix}*.json")
                     .OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
        {
            var docs = JsonSerializer.Deserialize<List<TDto>>(File.ReadAllText(path), JsonOptions);
            if (docs is null) continue;

            foreach (var doc in docs)
                yield return (path, doc);
        }
    }

    private static void EnsureUniqueId<TDto>(List<TDto> seen, TDto doc, string path, string kind)
        where TDto : IJsonDto
    {
        if (string.IsNullOrWhiteSpace(doc.Id))
            throw new InvalidDataException($"{kind} in '{path}' has empty id.");

        if (seen.Any(x => string.Equals(x.Id, doc.Id, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException($"Duplicate {kind} id '{doc.Id}' in '{path}'.");

        seen.Add(doc);
    }

    private interface IJsonDto
    {
        string Id { get; }
    }

    private static IReadOnlyList<LoreDefinition> LoadLore(string loreDir)
    {
        var seen = new List<LoreDefinitionDto>();
        var list = new List<LoreDefinition>();
        foreach (var (path, d) in LoadJsonDocs<LoreDefinitionDto>(loreDir, "lore"))
        {
            EnsureUniqueId(seen, d, path, "lore");
            list.Add(new LoreDefinition(
                d.Id,
                string.IsNullOrWhiteSpace(d.Title) ? d.Id : d.Title,
                d.Body ?? ""));
        }

        return list
            .OrderBy(l => l.Id, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static IReadOnlyList<DreamDefinition> LoadDreams(string dreamsDir)
    {
        var seen = new List<DreamDefinitionDto>();
        var list = new List<DreamDefinition>();
        foreach (var (path, d) in LoadJsonDocs<DreamDefinitionDto>(dreamsDir, "dreams"))
        {
            EnsureUniqueId(seen, d, path, "dream");
            list.Add(new DreamDefinition(
                d.Id,
                string.IsNullOrWhiteSpace(d.Title) ? d.Id : d.Title,
                d.Body ?? "",
                d.MinSleepHours > 0 ? d.MinSleepHours : SimConstants.DreamsMinSleep.TotalHours));
        }

        return list
            .OrderBy(d => d.MinSleepHours)
            .ThenBy(d => d.Id, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static IReadOnlyList<CosmeticDefinition> LoadCosmetics(string cosmeticsDir)
    {
        var seen = new List<CosmeticDefinitionDto>();
        var list = new List<CosmeticDefinition>();
        foreach (var (path, d) in LoadJsonDocs<CosmeticDefinitionDto>(cosmeticsDir, "cosmetics"))
        {
            EnsureUniqueId(seen, d, path, "cosmetic");

            if (d.MinTrust is < 0 or > 1)
                throw new InvalidDataException(
                    $"Cosmetic '{d.Id}' in '{path}': minTrust must be in 0..1 when set.");

            list.Add(new CosmeticDefinition(
                d.Id,
                string.IsNullOrWhiteSpace(d.DisplayName) ? d.Id : d.DisplayName,
                d.MinTrust));
        }

        return list
            .OrderBy(c => c.MinTrust ?? float.MaxValue)
            .ThenBy(c => c.Id, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static IReadOnlyList<SecretDefinition> LoadSecrets(string secretsDir)
    {
        var seen = new List<SecretDefinitionDto>();
        var list = new List<SecretDefinition>();
        foreach (var (path, d) in LoadJsonDocs<SecretDefinitionDto>(secretsDir, "secrets"))
        {
            if (!Enum.IsDefined(d.Kind))
                throw new InvalidDataException(
                    $"Secret '{d.Id}' in '{path}': unknown kind '{d.Kind}'.");

            var sequences = NormalizeSequences(d, path);
            if (sequences.Count == 0)
                throw new InvalidDataException(
                    $"Secret '{d.Id}' in '{path}' has no valid key sequences.");

            var repeatCount = ResolveRepeatCount(d, path);
            var conditions = new SecretConditions(
                d.Conditions?.Phases,
                d.Conditions?.RequiresAfterSleep,
                d.Conditions?.MinTrust,
                repeatCount);

            if (d.Kind == SecretKind.Ritual)
            {
                var repeats = repeatCount ?? SimConstants.DefaultRitualRepeatCount;
                foreach (var seq in sequences)
                {
                    var expandedLen = seq.Count * repeats;
                    if (expandedLen > SecretKeyCodes.WindowCapacity)
                        throw new InvalidDataException(
                            $"Secret '{d.Id}' in '{path}': ritual sequence length {expandedLen} exceeds window {SecretKeyCodes.WindowCapacity}.");
                }
            }

            EnsureUniqueId(seen, d, path, "secret");

            list.Add(new SecretDefinition(
                d.Id,
                string.IsNullOrWhiteSpace(d.DisplayName) ? d.Id : d.DisplayName,
                sequences,
                d.Kind,
                conditions,
                new SecretReward(
                    d.Reward?.LoreId,
                    d.Reward?.CosmeticId,
                    d.Reward?.ResourceId,
                    d.Reward?.Coins,
                    d.Reward?.ReactionId,
                    d.Reward?.ClipId,
                    d.Reward?.ReactionDurationSec,
                    d.Reward?.BlueprintId)));
        }

        return list;
    }

    private static IReadOnlyList<ShopItemDefinition> LoadShopItems(string shopDir)
    {
        var seen = new List<ShopItemDto>();
        var list = new List<ShopItemDefinition>();
        foreach (var (path, d) in LoadJsonDocs<ShopItemDto>(shopDir, "shop"))
        {
            EnsureUniqueId(seen, d, path, "shop item");

            var costs = NormalizeCosts(d.Costs);
            if (costs.Count == 0)
                throw new InvalidDataException($"Shop item '{d.Id}' in '{path}' has no costs.");

            list.Add(new ShopItemDefinition(
                d.Id,
                string.IsNullOrWhiteSpace(d.DisplayName) ? d.Id : d.DisplayName,
                d.Description ?? "",
                costs,
                string.IsNullOrWhiteSpace(d.GrantsCosmeticId) ? null : d.GrantsCosmeticId,
                string.IsNullOrWhiteSpace(d.GrantsBlueprintId) ? null : d.GrantsBlueprintId,
                NormalizeIdList(d.ReplacesOwnedIds),
                d.HungerDecayScale is > 0 ? d.HungerDecayScale.Value : 1f,
                d.MoodDecayScale is > 0 ? d.MoodDecayScale.Value : 1f,
                d.MoodOnBuy ?? 0f));
        }

        return list
            .OrderBy(i => i.Id, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static IReadOnlyList<string> NormalizeIdList(string[]? ids) =>
        (ids ?? [])
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

    private static IReadOnlyList<CraftRecipeDefinition> LoadCraftRecipes(string shopDir)
    {
        var seen = new List<CraftRecipeDto>();
        var list = new List<CraftRecipeDefinition>();
        foreach (var (path, d) in LoadJsonDocs<CraftRecipeDto>(shopDir, "craft"))
        {
            EnsureUniqueId(seen, d, path, "craft recipe");

            list.Add(new CraftRecipeDefinition(
                d.Id,
                string.IsNullOrWhiteSpace(d.DisplayName) ? d.Id : d.DisplayName,
                d.Description ?? "",
                string.IsNullOrWhiteSpace(d.RequiresBlueprintId) ? null : d.RequiresBlueprintId,
                NormalizeCosts(d.ResourceCosts),
                NormalizeIdList(d.ConsumeOwnedIds),
                string.IsNullOrWhiteSpace(d.ResultOwnedId) ? null : d.ResultOwnedId,
                string.IsNullOrWhiteSpace(d.ResultCosmeticId) ? null : d.ResultCosmeticId,
                string.IsNullOrWhiteSpace(d.ResultBlueprintId) ? null : d.ResultBlueprintId));
        }

        return list
            .OrderBy(r => r.Id, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static IReadOnlyList<CareActionDefinition> LoadCareActions(string careDir)
    {
        var seen = new List<CareActionDto>();
        var list = new List<CareActionDefinition>();
        foreach (var (path, d) in LoadJsonDocs<CareActionDto>(careDir, "care"))
        {
            EnsureUniqueId(seen, d, path, "care action");

            CareAskRule? ask = null;
            if (d.Ask is { } askDto)
            {
                if (!Enum.TryParse<NeedAxis>(askDto.Axis, ignoreCase: true, out var axis) ||
                    !Enum.IsDefined(axis))
                    throw new InvalidDataException(
                        $"Care action '{d.Id}' in '{path}': unknown ask axis '{askDto.Axis}'.");

                ask = new CareAskRule(
                    axis,
                    askDto.MaxNeedInclusive ?? 0.3f,
                    askDto.Priority ?? 0,
                    askDto.ClickCost is > 0 ? askDto.ClickCost.Value : SimConstants.PromptClickCost);
            }

            IReadOnlyList<WeightedReaction>? pool = null;
            if (d.ReactionPool is { Length: > 0 })
            {
                var entries = new List<WeightedReaction>(d.ReactionPool.Length);
                foreach (var entry in d.ReactionPool)
                {
                    if (entry is null || string.IsNullOrWhiteSpace(entry.Id)) continue;
                    if (entry.Weight is not > 0)
                        throw new InvalidDataException(
                            $"Care action '{d.Id}' in '{path}': reactionPool entry '{entry.Id}' needs weight > 0.");
                    entries.Add(new WeightedReaction(
                        entry.Id.Trim(),
                        entry.Weight.Value,
                        string.IsNullOrWhiteSpace(entry.RequiresOwnedItemId) ? null : entry.RequiresOwnedItemId.Trim(),
                        entry.HungerBonus ?? 0f,
                        entry.MoodBonus ?? 0f,
                        entry.EnergyBonus ?? 0f,
                        entry.ThirstBonus ?? 0f));
                }

                if (entries.Count > 0)
                    pool = entries;
            }

            var costs = NormalizeCosts(d.Costs);

            if (d.RequiresAvailableReaction && (ask is not null || pool is { Count: > 0 } ||
                                                 string.IsNullOrWhiteSpace(d.ReactionId)))
                throw new InvalidDataException($"Care action '{d.Id}' must declare exactly one immediate reaction.");

            list.Add(new CareActionDefinition(
                d.Id,
                string.IsNullOrWhiteSpace(d.MessageKey) ? d.Id : d.MessageKey,
                string.IsNullOrWhiteSpace(d.DisplayLabel) ? d.Id : d.DisplayLabel,
                d.HungerDelta ?? 0f,
                d.MoodDelta ?? 0f,
                d.EnergyDelta ?? 0f,
                d.ThirstDelta ?? 0f,
                string.IsNullOrWhiteSpace(d.ReactionId) ? null : d.ReactionId,
                ask,
                pool,
                costs.Count == 0 ? null : costs,
                d.GrantsCareToken ?? true,
                d.RequiresAvailableReaction));
        }

        return list.Count == 0
            ? BuiltInCareActions.All
            : list.OrderBy(a => a.Id, StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static IReadOnlyDictionary<string, int> NormalizeCosts(Dictionary<string, int>? costs)
    {
        var result = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        if (costs is null) return result;
        foreach (var (key, value) in costs)
        {
            if (string.IsNullOrWhiteSpace(key) || value <= 0) continue;
            result[key.Trim()] = value;
        }

        return result;
    }

    private static int? ResolveRepeatCount(SecretDefinitionDto d, string path)
    {
        if (d.Kind != SecretKind.Ritual)
        {
            if (d.Conditions?.RepeatCount is not null)
                throw new InvalidDataException(
                    $"Secret '{d.Id}' in '{path}': repeatCount is only valid for ritual kind.");
            return null;
        }

        var n = d.Conditions?.RepeatCount ?? SimConstants.DefaultRitualRepeatCount;
        if (n < 2)
            throw new InvalidDataException(
                $"Secret '{d.Id}' in '{path}': ritual repeatCount must be >= 2.");
        return n;
    }

    private static IReadOnlyList<IReadOnlyList<byte>> NormalizeSequences(SecretDefinitionDto d, string path)
    {
        if (d.Sequences is null || d.Sequences.Length == 0)
            throw new InvalidDataException($"Secret '{d.Id}' in '{path}' missing sequences.");

        var result = new List<IReadOnlyList<byte>>();
        for (var si = 0; si < d.Sequences.Length; si++)
        {
            var raw = d.Sequences[si];
            if (raw is null || raw.Length == 0)
                throw new InvalidDataException(
                    $"Secret '{d.Id}' in '{path}': sequence[{si}] is empty.");

            if (raw.Length > SecretKeyCodes.WindowCapacity)
                throw new InvalidDataException(
                    $"Secret '{d.Id}' in '{path}': sequence[{si}] length {raw.Length} exceeds window {SecretKeyCodes.WindowCapacity}.");

            var seq = new byte[raw.Length];
            for (var i = 0; i < raw.Length; i++)
            {
                if (!SecretKeyCodes.TryParse(raw[i], out var vk))
                    throw new InvalidDataException(
                        $"Secret '{d.Id}' in '{path}': sequence[{si}] token '{raw[i]}' is not a trackable key (A-Z/0-9).");
                seq[i] = vk;
            }

            result.Add(seq);
        }

        return result;
    }

    private Dictionary<string, ClipContent> LoadClips(Dictionary<string, ClipMetaDto>? clips)
    {
        var result = new Dictionary<string, ClipContent>(StringComparer.OrdinalIgnoreCase);
        if (clips is null) return result;

        foreach (var (id, def) in clips)
        {
            if (def is null || string.IsNullOrWhiteSpace(def.Folder)) continue;
            var folder = def.Folder.Replace('\\', '/');
            result[id] = new ClipContent(
                id,
                folder,
                def.Loop ?? true,
                def.Stride is > 0 ? def.Stride.Value : 1,
                def.Overlay,
                CountPngFrames(folder));
        }

        return result;
    }

    private int CountPngFrames(string relativeFolder)
    {
        var dir = Path.Combine(
            SpritesRoot,
            relativeFolder.Replace('/', Path.DirectorySeparatorChar));
        if (!Directory.Exists(dir)) return 0;
        return Directory.GetFiles(dir, "*.png").Length;
    }

    private void SyncOneShotDurations()
    {
        if (Fps <= 0) return;

        foreach (var id in _behaviors.Keys.ToArray())
        {
            var behavior = _behaviors[id];
            if (!_clips.TryGetValue(behavior.ClipId, out var clip)) continue;
            if (clip.Loop || clip.FrameCount <= 0) continue;

            var stride = Math.Max(1, behavior.Stride > 0 ? behavior.Stride : clip.Stride);
            var needed = TimeSpan.FromSeconds(clip.FrameCount * (double)stride / Fps);
            if (behavior.Duration is { } d && d >= needed)
                continue;

            _behaviors[id] = behavior with { Duration = needed };
        }
    }

    private static Dictionary<string, BehaviorContent> LoadBehaviors(Dictionary<string, BehaviorMetaDto>? behaviors)
    {
        var result = new Dictionary<string, BehaviorContent>(StringComparer.OrdinalIgnoreCase);
        if (behaviors is null) return result;

        foreach (var (id, def) in behaviors)
        {
            if (def is null || string.IsNullOrWhiteSpace(def.Clip)) continue;
            if (def.Priority is not { } priority)
                throw new InvalidDataException($"Behavior '{id}' in pet.meta.json is missing priority.");

            TimeSpan? duration = def.DurationSec is > 0
                ? TimeSpan.FromSeconds(def.DurationSec.Value)
                : null;

            result[id] = new BehaviorContent(
                id,
                def.Clip,
                priority,
                duration,
                def.Stride is > 0 ? def.Stride.Value : 1,
                def.Overlay);
        }

        return result;
    }

    private void SeedBuiltIns()
    {
        void EnsureClip(string id, string folder, bool loop = true)
        {
            if (_clips.ContainsKey(id)) return;
            _clips[id] = new ClipContent(
                id, folder, Loop: loop, Stride: 1, Overlay: null, FrameCount: CountPngFrames(folder));
        }

        void EnsureBehavior(string id, string clip, int priority, TimeSpan? duration, int stride = 1, string? overlay = null)
        {
            if (!_behaviors.ContainsKey(id))
                _behaviors[id] = new BehaviorContent(id, clip, priority, duration, stride, overlay);
        }

        EnsureClip(ClipIds.Idle, "idle");
        EnsureClip(ClipIds.Eating, "eating", loop: false);
        EnsureClip(ClipIds.Drinking, "drinking", loop: false);
        EnsureClip(ClipIds.Stroke, "stroke", loop: false);
        EnsureClip(ClipIds.Happy, "idle");
        EnsureClip(ClipIds.Sleep, "sleep");
        EnsureClip(ClipIds.StartRepose, "start-repose", loop: false);
        EnsureClip(ClipIds.Repose, "repose");
        EnsureClip(ClipIds.WakeUp, "wake-up", loop: false);
        EnsureClip(ClipIds.WantDrink, "want-drink");
        EnsureClip(ClipIds.IdleTwo, "idle-2", loop: false);

        EnsureBehavior(BehaviorIds.Idle, ClipIds.Idle, BehaviorPriorities.Idle, null);
        EnsureBehavior(BehaviorIds.Bored, ClipIds.Idle, BehaviorPriorities.Bored, null, stride: 2);
        EnsureBehavior(BehaviorIds.Repose, ClipIds.Repose, BehaviorPriorities.Repose, null, stride: 3);
        EnsureBehavior(BehaviorIds.Sleep, ClipIds.Sleep, BehaviorPriorities.Sleep, null, stride: 3);
        EnsureBehavior(BehaviorIds.Asking, ClipIds.Idle, BehaviorPriorities.Asking, null, overlay: OverlayIds.Ask);
        EnsureBehavior(BehaviorIds.WantDrink, ClipIds.WantDrink, BehaviorPriorities.Asking, null);
        EnsureBehavior(BehaviorIds.IdleTwo, ClipIds.IdleTwo, BehaviorPriorities.IdleTwo, SimConstants.IdleTwoFlash);
        EnsureBehavior(BehaviorIds.Happy, ClipIds.Happy, BehaviorPriorities.Happy, SimConstants.HappyFlash, overlay: OverlayIds.Hearts);
        EnsureBehavior(BehaviorIds.Eating, ClipIds.Eating, BehaviorPriorities.Eating, SimConstants.EatingFlash);
        EnsureBehavior(BehaviorIds.Drinking, ClipIds.Drinking, BehaviorPriorities.Drinking, SimConstants.DrinkingFlash);
        EnsureBehavior(BehaviorIds.Stroke, ClipIds.Stroke, BehaviorPriorities.Stroke, SimConstants.StrokeFlash);
        EnsureBehavior(BehaviorIds.StartRepose, ClipIds.StartRepose, BehaviorPriorities.StartRepose, SimConstants.StartReposeFlash, stride: 3);
        EnsureBehavior(BehaviorIds.WakeUp, ClipIds.WakeUp, BehaviorPriorities.WakeUp, SimConstants.WakeUpFlash, stride: 3);
        EnsureBehavior(BehaviorIds.MissedYou, ClipIds.Happy, BehaviorPriorities.MissedYou, SimConstants.MissedYouFlash, overlay: OverlayIds.Hearts);
        EnsureBehavior(BehaviorIds.PhaseMorning, ClipIds.Happy, BehaviorPriorities.Phase, SimConstants.PhaseTransitionFlash, overlay: OverlayIds.Hearts);
        EnsureBehavior(BehaviorIds.PhaseEvening, ClipIds.Happy, BehaviorPriorities.Phase, SimConstants.PhaseTransitionFlash, overlay: OverlayIds.Hearts);
        EnsureBehavior(BehaviorIds.PhaseNight, ClipIds.Sleep, BehaviorPriorities.Phase, SimConstants.PhaseTransitionFlash);
        EnsureBehavior(BehaviorIds.StyleChaos, ClipIds.Happy, BehaviorPriorities.Style, SimConstants.ClickChaosFlash, overlay: OverlayIds.Hearts);
    }

    private sealed class LoreDefinitionDto : IJsonDto
    {
        public string Id { get; set; } = "";
        public string Title { get; set; } = "";
        public string Body { get; set; } = "";
    }

    private sealed class DreamDefinitionDto : IJsonDto
    {
        public string Id { get; set; } = "";
        public string Title { get; set; } = "";
        public string Body { get; set; } = "";
        public double MinSleepHours { get; set; }
    }

    private sealed class CosmeticDefinitionDto : IJsonDto
    {
        public string Id { get; set; } = "";
        public string DisplayName { get; set; } = "";
        public float? MinTrust { get; set; }
    }

    private sealed class SecretDefinitionDto : IJsonDto
    {
        public string Id { get; set; } = "";
        public string DisplayName { get; set; } = "";
        public string[][]? Sequences { get; set; }
        public SecretKind Kind { get; set; } = SecretKind.Keys;
        public SecretConditionsDto? Conditions { get; set; }
        public SecretRewardDto? Reward { get; set; }
    }

    private sealed class SecretConditionsDto
    {
        public DayPhase[]? Phases { get; set; }
        public bool? RequiresAfterSleep { get; set; }
        public float? MinTrust { get; set; }
        public int? RepeatCount { get; set; }
    }

    private sealed class SecretRewardDto
    {
        public string? LoreId { get; set; }
        public string? CosmeticId { get; set; }
        public string? ResourceId { get; set; }
        public int? Coins { get; set; }
        public string? ReactionId { get; set; }
        public string? ClipId { get; set; }
        public double? ReactionDurationSec { get; set; }
        public string? BlueprintId { get; set; }
    }

    private sealed class ShopItemDto : IJsonDto
    {
        public string Id { get; set; } = "";
        public string DisplayName { get; set; } = "";
        public string? Description { get; set; }
        public Dictionary<string, int>? Costs { get; set; }
        public string? GrantsCosmeticId { get; set; }
        public string? GrantsBlueprintId { get; set; }
        public string[]? ReplacesOwnedIds { get; set; }
        public float? HungerDecayScale { get; set; }
        public float? MoodDecayScale { get; set; }
        public float? MoodOnBuy { get; set; }
    }

    private sealed class CraftRecipeDto : IJsonDto
    {
        public string Id { get; set; } = "";
        public string DisplayName { get; set; } = "";
        public string? Description { get; set; }
        public string? RequiresBlueprintId { get; set; }
        public Dictionary<string, int>? ResourceCosts { get; set; }
        public string[]? ConsumeOwnedIds { get; set; }
        public string? ResultOwnedId { get; set; }
        public string? ResultCosmeticId { get; set; }
        public string? ResultBlueprintId { get; set; }
    }

    private sealed class CareActionDto : IJsonDto
    {
        public string Id { get; set; } = "";
        public string? MessageKey { get; set; }
        public string? DisplayLabel { get; set; }
        public float? HungerDelta { get; set; }
        public float? MoodDelta { get; set; }
        public float? EnergyDelta { get; set; }
        public float? ThirstDelta { get; set; }
        public string? ReactionId { get; set; }
        public ReactionPoolEntryDto[]? ReactionPool { get; set; }
        public CareAskDto? Ask { get; set; }
        public Dictionary<string, int>? Costs { get; set; }
        public bool? GrantsCareToken { get; set; }
        public bool RequiresAvailableReaction { get; set; }
    }

    private sealed class ReactionPoolEntryDto
    {
        public string? Id { get; set; }
        public int? Weight { get; set; }
        public string? RequiresOwnedItemId { get; set; }
        public float? HungerBonus { get; set; }
        public float? MoodBonus { get; set; }
        public float? EnergyBonus { get; set; }
        public float? ThirstBonus { get; set; }
    }

    private sealed class CareAskDto
    {
        public string? Axis { get; set; }
        public float? MaxNeedInclusive { get; set; }
        public int? Priority { get; set; }
        public int? ClickCost { get; set; }
    }

    private sealed class PetMetaDto
    {
        public int FrameWidth { get; set; }
        public int FrameHeight { get; set; }
        public double PixelScale { get; set; }
        public double Fps { get; set; }
        public Dictionary<string, ClipMetaDto>? Clips { get; set; }
        public Dictionary<string, BehaviorMetaDto>? Behaviors { get; set; }
    }

    private sealed class ClipMetaDto
    {
        public string? Folder { get; set; }
        public bool? Loop { get; set; }
        public int? Stride { get; set; }
        public string? Overlay { get; set; }
    }

    private sealed class BehaviorMetaDto
    {
        public string? Clip { get; set; }
        public int? Stride { get; set; }
        public string? Overlay { get; set; }
        public double? DurationSec { get; set; }
        public int? Priority { get; set; }
    }
}
