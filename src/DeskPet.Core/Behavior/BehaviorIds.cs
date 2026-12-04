namespace DeskPet.Core.Behavior;

public static class BehaviorIds
{
    public const string Idle = "idle";
    public const string Bored = "bored";
    public const string Repose = "repose";
    public const string StartRepose = "start.repose";
    public const string Sleep = "sleep";
    public const string WakeUp = "wake.up";
    public const string Asking = "asking";
    public const string WantDrink = "want.drink";
    public const string Happy = "happy";
    public const string Eating = "eating";
    public const string EatingTwo = "eating.two";
    public const string Drinking = "drinking";
    public const string Stroke = "stroke";
    public const string IdleTwo = "idle.two";
    public const string Walk = "walk";
    public const string PlayToy = "play.toy";
    public const string MissedYou = "missed_you";
    public const string PhaseMorning = "phase.morning";
    public const string PhaseEvening = "phase.evening";
    public const string PhaseNight = "phase.night";
    public const string StyleChaos = "style.click_chaos";
}

public static class ClipIds
{
    public const string Idle = "idle";
    public const string Eating = "eating";
    public const string EatingTwo = "eating.two";
    public const string Drinking = "drinking";
    public const string Stroke = "stroke";
    public const string Happy = "happy";
    public const string Sleep = "sleep";
    public const string StartRepose = "start.repose";
    public const string Repose = "repose";
    public const string WakeUp = "wake.up";
    public const string WantDrink = "want.drink";
    public const string IdleTwo = "idle.two";
}

public static class BehaviorPriorities
{
    public const int Sleep = 100;
    public const int Preview = 200;
    public const int Eating = 80;
    public const int Drinking = 80;
    public const int Secret = 70;
    public const int WakeUp = 65;
    public const int Happy = 60;
    public const int Stroke = 60;
    public const int MissedYou = 65;
    public const int StartRepose = 55;
    public const int Asking = 40;
    public const int Phase = 35;
    public const int Style = 30;
    public const int Repose = 25;
    public const int Bored = 20;
    public const int IdleTwo = 15;
    public const int Idle = 0;
}
