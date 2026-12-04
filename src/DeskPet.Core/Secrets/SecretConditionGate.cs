namespace DeskPet.Core.Secrets;

public static class SecretConditionGate
{
    public static bool ConditionsMet(SecretConditions conditions, in SecretMatchContext context)
    {
        if (conditions.RequiresAfterSleep == true && !context.JustWokeFromSleep)
            return false;
        if (conditions.MinTrust is { } minTrust && context.Trust < minTrust)
            return false;
        if (conditions.Phases is { Length: > 0 } phases)
        {
            for (var i = 0; i < phases.Length; i++)
            {
                if (phases[i] == context.Phase)
                    return true;
            }

            return false;
        }

        return true;
    }
}
