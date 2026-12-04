namespace DeskPet.Core.Events;

internal static class PetEventLog
{
    public static void Add(ref List<IPetEvent>? events, IPetEvent e)
    {
        (events ??= new List<IPetEvent>(4)).Add(e);
    }
}
