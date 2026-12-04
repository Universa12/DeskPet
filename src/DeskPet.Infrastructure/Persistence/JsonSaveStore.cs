using System.Text.Json;
using DeskPet.Core;
using DeskPet.Core.Abstractions;
using DeskPet.Core.Persistence;

namespace DeskPet.Infrastructure.Persistence;

public sealed class JsonSaveStore : ISaveStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true
    };

    private readonly string _path;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public JsonSaveStore()
    {
        _path = AppPaths.SaveFile;
    }

    public async Task<PetSaveData?> LoadAsync(CancellationToken ct = default)
    {
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (!File.Exists(_path))
                return null;

            using var stream = File.OpenRead(_path);
            return await JsonSerializer.DeserializeAsync<PetSaveData>(stream, Options, ct).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task SaveAsync(PetSaveData data, CancellationToken ct = default)
    {
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            var dir = Path.GetDirectoryName(_path)!;
            Directory.CreateDirectory(dir);
            var temp = Path.Combine(dir, "save.json.tmp");
            using (var stream = File.Create(temp))
            {
                await JsonSerializer.SerializeAsync(stream, data, Options, ct).ConfigureAwait(false);
            }

            if (File.Exists(_path))
                File.Replace(temp, _path, destinationBackupFileName: null);
            else
                File.Move(temp, _path);
        }
        finally
        {
            _gate.Release();
        }
    }
}
