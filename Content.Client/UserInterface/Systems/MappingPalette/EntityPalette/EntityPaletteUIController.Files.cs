using Robust.Client.UserInterface;
using Robust.Shared.ContentPack;
using Robust.Shared.Serialization.Manager;
using Robust.Shared.Serialization.Markdown;
using Robust.Shared.Utility;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using YamlDotNet.RepresentationModel;

namespace Content.Client.UserInterface.Systems.MappingPalette.EntityPalette;

public partial class EntityPaletteUIController
{

    private readonly ResPath _entityPalettesDir = new("/MappingPalette/EntityPalettes");
    private readonly ResPath _palettesDir = new("/MappingPalette");

    [Dependency]
    private IFileDialogManager _dialogManager = default!;
    [Dependency]
    private ISerializationManager _serializationManager = default!;
    [Dependency]
    private IResourceManager _resourceManager = default!;

    private EntityPalette ReadPaletteFromStream(Stream stream)
    {
        using StreamReader reader = new(stream, leaveOpen: true);

        YamlStream yaml = new YamlStream();
        yaml.Load(reader);

        if (!yaml.Documents.Any())
            throw new InvalidDataException("Palette was empty.");

        var result = _serializationManager.Read<EntityPalette>(yaml.Documents[0].RootNode.ToDataNode(), notNullableOverride: true);

        return result;
    }

    private void WritePaletteToStream(Stream stream, EntityPalette palette)
    {
        using StreamWriter writer = new(stream, leaveOpen: true);

        var rootNode = _serializationManager.WriteValue(palette, notNullableOverride: true).ToYamlNode();
        var yamlStream = new YamlStream
        {
            new YamlDocument(rootNode)
        };

        yamlStream.Save(writer, false);
    }

    private void FirstLoadPalettes(IWritableDirProvider storage)
    {
        // TODO: Implement default palettes
        storage.CreateDir(_palettesDir);
        storage.CreateDir(_entityPalettesDir);
        // var palettesDir = storage.OpenSubdirectory(_palettesDir);
        // using var stream = storage.Open(_entityPalettesDir, FileMode.CreateNew);

        // ... load default palettes from the resources
        // ... write default palettes to the stream
        // ???
        // Profit
    }

    private void LoadPalettes()
    {
        var storage = _resourceManager.UserData;

        if (!storage.Exists(_entityPalettesDir) || !storage.IsDir(_entityPalettesDir))
            FirstLoadPalettes(storage);

        var entityPalettesDir = storage.OpenSubdirectory(_entityPalettesDir);

        IEnumerable<ResPath>? files = null;

        try
        {
            (files, _) = entityPalettesDir.Find("*.yaml");
        }
        catch (NotImplementedException) // TODO: VirtualWritableDirProvider.Find is not Implemented, don't blame me. c2ebe0e4
        {
            files = new List<ResPath>();
        }

        foreach (var file in files)
        {
            try
            {
                using var stream = entityPalettesDir.Open(file, FileMode.Open, FileAccess.Read, FileShare.None);

                var palette = ReadPaletteFromStream(stream);

                _palettes.Add(palette);
            }
            catch (Exception e)
            {
                _logger.Error($"Failed to load entity palette from {file}: {e}");
            }
        }

        _palettes.Sort((a, b) => StringComparer.OrdinalIgnoreCase.Compare(a.Name, b.Name));
    }

    private void SavePaletteToUserStorage(EntityPalette palette)
    {
        var storage = _resourceManager.UserData;
        var entityPalettesDir = storage.OpenSubdirectory(_entityPalettesDir);

        try
        {
            // TODO: Implement atomic palette saving
            using var stream = entityPalettesDir.Open(new ResPath($"/{palette.Id}.yaml"), FileMode.Create, FileAccess.Write, FileShare.None);
            WritePaletteToStream(stream, palette);
        }
        catch (Exception e)
        {
            _logger.Error($"Failed to save entity palette {palette.Name} - {palette.Id}: {e}");
            throw;
        }
    }

    private void DeletePaletteFromUserStorage(EntityPalette palette)
    {
        var storage = _resourceManager.UserData;
        var entityPalettesDir = storage.OpenSubdirectory(_entityPalettesDir);
        try
        {
            entityPalettesDir.Delete(new ResPath($"/{palette.Id}.yaml"));
        }
        catch (Exception e)
        {
            _logger.Error($"Failed to delete entity palette {palette.Name} - {palette.Id}: {e}");
            throw;
        }
    }

    private async Task ImportPalette()
    {
        if (_window == null || _window.Disposed)
            return;

        if (!CurrentState.All(PaletteUIState.Default))
            return;

        CurrentState = PaletteUIState.ImExporting;
        UpdatePaletteMenu();

        try
        {
            await using var file =
                await _dialogManager.OpenFile(
                    new FileDialogFilters(
                        new FileDialogFilters.Group("yml"),
                        new FileDialogFilters.Group("*")
                        ),
                    FileAccess.Read);

            if (_window == null || _window.Disposed)
                return;

            if (file == null)
                return;

            EntityPalette? palette = null;
            try
            {
                palette = ReadPaletteFromStream(file);
                palette.Id = Guid.NewGuid().ToString("N");
            }
            catch (Exception ex)
            {
                _logger.Error($"Error when importing palette: {ex}");
            }

            if (palette != null)
            {
                SavePaletteToUserStorage(palette);
                _palettes.Add(palette);
            }

        }
        finally
        {
            CurrentState = PaletteUIState.Default;
            UpdatePaletteMenu();
        }

    }

    private async Task ExportPalette()
    {
        if (_window == null || _window.Disposed)
            return;

        if (!CurrentState.All(PaletteUIState.Default))
            return;

        CurrentState = PaletteUIState.ImExporting;
        UpdatePaletteMenu();

        try
        {
            if (_selectedPalette == null)
                return;

            var expotingPalette = _selectedPalette;

            var file = await _dialogManager.SaveFile(
                new FileDialogFilters(
                    new FileDialogFilters.Group("yml"),
                    new FileDialogFilters.Group("*")
                    ));


            await using var stream = file?.fileStream;

            if (stream == null)
                return;

            try
            {
                WritePaletteToStream(stream, expotingPalette);
            }
            catch (Exception ex)
            {
                _logger.Error($"Error when exporting palette: {ex}");
            }
        }
        finally
        {
            CurrentState = PaletteUIState.Default;
            UpdatePaletteMenu();
        }
    }
}
