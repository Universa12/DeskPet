namespace DeskPet.Core.Simulation;

public static class SimConstants
{
    public static readonly TimeSpan TickInterval = TimeSpan.FromSeconds(2);
    public static readonly TimeSpan AfkThreshold = TimeSpan.FromMinutes(5);
    public static readonly TimeSpan ReposeThreshold = TimeSpan.FromMinutes(30);
    public static readonly TimeSpan PromptCooldown = TimeSpan.FromMinutes(12);
    public static readonly TimeSpan HappyFlash = TimeSpan.FromSeconds(4);
    public static readonly TimeSpan StartReposeFlash = TimeSpan.FromSeconds(5);
    public static readonly TimeSpan WakeUpFlash = TimeSpan.FromSeconds(4.7);
    public static readonly TimeSpan EatingFlash = TimeSpan.FromSeconds(2.5);
    public static readonly TimeSpan DrinkingFlash = TimeSpan.FromSeconds(2.5);
    public static readonly TimeSpan StrokeFlash = TimeSpan.FromSeconds(2.5);
    public static readonly TimeSpan IdleTwoFlash = TimeSpan.FromSeconds(3.4);
    public static readonly TimeSpan AutosaveInterval = TimeSpan.FromMinutes(2);
    public static readonly TimeSpan OfflineCatchupMinGap = TimeSpan.FromMinutes(2);
    public static readonly TimeSpan LongAbsenceForWakeEvent = TimeSpan.FromHours(1);
    public static readonly TimeSpan MissedYouThreshold = TimeSpan.FromHours(6);

    public static readonly TimeSpan PostSleepLinger = TimeSpan.FromSeconds(5);

    public const int MaxInputEventsPerSecond = 40;
    public const double RenderFps = 11;

    public const float HungerDecayPerHourAwake = 0.08f;
    public const float ThirstDecayPerHourAwake = 0.07f;
    public const float MoodDecayPerHourAfk = 0.10f;
    public const float MoodDecayAfkScale = 0.35f;
    public const float EnergyIdleDecayPerHour = 0.03f;

    public const float EnergyPerClick = 0.0025f;
    public const float EnergyPerKey = 0.0012f;
    public const float HourlyEnergyCap = 0.28f;
    public const float MoodFromEnergyScale = 0.15f;

    public const float SleepHungerDriftPerHour = 0.02f;
    public const float SleepThirstDriftPerHour = 0.018f;
    public const float SleepMoodDriftPerHour = 0.015f;
    public const float SleepEnergyRestorePerHour = 0.04f;

    public const float PromptHungerThreshold = 0.38f;
    public const float PromptThirstThreshold = 0.32f;
    public const int PromptClickCost = 40;

    public const float PetMoodBoost = 0.06f;
    public const float FeedHungerBoost = 0.28f;
    public const float WaterThirstBoost = 0.18f;
    public const float WaterEnergyBoost = 0.08f;

    public const float BoredMoodThreshold = 0.35f;
    public const float OfflineCatchupMaxHours = 12f;

    public const float TrustPerPet = 0.015f;
    public const float TrustPerCare = 0.04f;
    public const float HourlyTrustCap = 0.12f;
    public static readonly TimeSpan TrustPetCooldown = TimeSpan.FromSeconds(45);
    public static readonly TimeSpan PetMoodCooldown = TrustPetCooldown;
    public const float HourlyPetMoodCap = 0.12f;

    public const int SteadyTypingMinKeys = 8;
    public const int SteadyTypingMaxClicks = 2;
    public const int ClickChaosMinClicks = 10;
    public const int ClickChaosMaxKeys = 2;
    public const float SteadyTypingMoodBoost = 0.02f;
    public static readonly TimeSpan SteadyTypingCooldown = TimeSpan.FromSeconds(30);
    public static readonly TimeSpan ClickChaosCooldown = TimeSpan.FromSeconds(45);
    public static readonly TimeSpan ClickChaosFlash = TimeSpan.FromSeconds(2.5);

    public static readonly TimeSpan MissedYouFlash = TimeSpan.FromSeconds(6);
    public static readonly TimeSpan PhaseTransitionFlash = TimeSpan.FromSeconds(3);
    public const float MorningHungerDecayScale = 1.15f;
    public const float EveningMoodDecayScale = 0.85f;

    public const string DefaultDisplayName = "Pixel";
    public const int MaxDisplayNameLength = 24;
    public const string ReactionMissedYou = Behavior.BehaviorIds.MissedYou;
    public const string ReactionRested = "rested";
    public const string PromptFoodKey = "prompt.food";
    public const string PromptWaterKey = "prompt.water";
    public const string PromptTreatKey = "prompt.treat";
    public const string DefaultResourceId = Economy.ResourceIds.Coins;

    public const int DefaultRitualRepeatCount = 3;

    public const float CoinsPerClick = 0.018f;
    public const float CoinsPerKey = 0.009f;
    public const float TrustCoinDropBonus = 0.75f;
    public const float HourlyCoinCap = 5f;
    public const int CareTokensPerCareAction = 1;
    public const int TreatCoinCost = 50;
    public const float TreatMoodBoost = 0.12f;
    public const float DreamsPerSleepHour = 0.5f;
    public const int DreamsPerWakeCap = 4;
    public static readonly TimeSpan DreamsMinSleep = TimeSpan.FromMinutes(30);

    public const float DreamUnlockChance = 0.30f;
}
