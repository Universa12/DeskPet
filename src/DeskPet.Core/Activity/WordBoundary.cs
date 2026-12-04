namespace DeskPet.Core.Activity;

public static class WordBoundary
{
    private const int VkTab = 0x09;
    private const int VkReturn = 0x0D;
    private const int VkSpace = 0x20;
    private const int Vk0 = 0x30;
    private const int Vk9 = 0x39;
    private const int VkA = 0x41;
    private const int VkZ = 0x5A;
    private const int VkNumpad0 = 0x60;
    private const int VkNumpad9 = 0x69;
    private const int VkOem1 = 0xBA;
    private const int VkOem3 = 0xC0;
    private const int VkOem4 = 0xDB;
    private const int VkOem8 = 0xDF;

    public static bool IsWordChar(int virtualKey) =>
        virtualKey is (>= Vk0 and <= Vk9)
            or (>= VkA and <= VkZ)
            or (>= VkNumpad0 and <= VkNumpad9);

    private static bool IsWordBoundary(int virtualKey) =>
        virtualKey is VkSpace or VkReturn or VkTab
            or (>= VkOem1 and <= VkOem3)
            or (>= VkOem4 and <= VkOem8);

    public static int OnKey(int virtualKey, ref bool inWord)
    {
        if (IsWordChar(virtualKey))
        {
            inWord = true;
            return 0;
        }

        if (IsWordBoundary(virtualKey) && inWord)
        {
            inWord = false;
            return 1;
        }

        return 0;
    }
}
