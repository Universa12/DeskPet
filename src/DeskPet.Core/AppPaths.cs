namespace DeskPet.Core;

public static class AppPaths
{
    public const string FolderName = "DeskPet";

    public static string Root
    {
        get
        {
            var path = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                FolderName);
            Directory.CreateDirectory(path);
            return path;
        }
    }

    public static string SaveFile => Path.Combine(Root, "save.json");
    public static string LogsDirectory
    {
        get
        {
            var path = Path.Combine(Root, "logs");
            Directory.CreateDirectory(path);
            return path;
        }
    }
}
