using Content.Client.Chemistry.UI;
using Content.Client.Mapping;
using Content.Client.Stylesheets.Palette;
using Content.Client.UserInterface.Controls;
using Content.Client.UserInterface.Systems.MappingPalette.EntityPalette.Windows;
using Content.Shared.Weapons.Melee.Events;
using Robust.Client.Placement;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controllers;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.CustomControls;
using Robust.Shared;
using Robust.Shared.Configuration;
using Robust.Shared.ContentPack;
using Robust.Shared.Enums;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.Manager;
using Robust.Shared.Serialization.Markdown;
using Robust.Shared.Utility;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using YamlDotNet.RepresentationModel;
using static Robust.Client.UserInterface.Controls.BaseButton;
using static Robust.Client.UserInterface.Controls.LineEdit;

namespace Content.Client.UserInterface.Systems.MappingPalette.EntityPalette;

public sealed partial class EntityPaletteUIController : UIController, IOnSystemChanged<PlacementSystem>, IOnSystemChanged<MappingPickerSystem>
{
    private EntityPaletteWindow? _window;

    private List<EntityPalette> _palettes = new();

    private EntityPalette? _selectedPalette;

    [Dependency] private ILocalizationManager _loc = default!;

    private ResPath _entityPalettesDir = new("/MappingPalette/EntityPalettes");
    private ResPath _palettesDir = new("/MappingPalette");

    [Dependency]
    private IConfigurationManager _cfg = default!;
    [Dependency]
    private IFileDialogManager _dialogManager = default!;
    [UISystemDependency]
    private PlacementSystem _placement = default!;
    [UISystemDependency]
    private MappingPickerSystem _mappingPicker = default!;
    [Dependency]
    private ILogManager _logManager = default!;
    [Dependency]
    private ISerializationManager _serializationManager = default!;
    [Dependency]
    private IResourceManager _resourceManager = default!;
    [Dependency]
    private IPrototypeManager _prototype = default!;

    private ISawmill _logger = default!;

    public event Action<EntityPalette>? OnPaletteSelected;

    public override void Initialize()
    {
        _logger = _logManager.GetSawmill("entitypaletteuicontroller");
        LoadPalettes();
    }

    private void LoadPalettes()
    {
        var storage = _resourceManager.UserData;

        if (!storage.Exists(_entityPalettesDir) || !storage.IsDir(_entityPalettesDir))
            FirstLoadPalettes(storage);

        var entityPalettesDir = storage.OpenSubdirectory(_entityPalettesDir);

        var (files, _) = entityPalettesDir.Find("*.yaml");

        if (files.Count() == 0)
            FirstLoadPalettes(storage);

        foreach (var file in files)
        {
            try
            {
                using var stream = entityPalettesDir.Open(file, FileMode.Open, FileAccess.Read, FileShare.None);
                using StreamReader reader = new(stream);

                YamlStream yaml = new YamlStream();
                yaml.Load(reader);

                var palette = _serializationManager.Read<EntityPalette>(yaml.Documents[0].RootNode.ToDataNode(), notNullableOverride: true);

                _palettes.Add(palette);
            }
            catch (Exception e)
            {
                _logger.Error($"Failed to load entity palette from {file}: {e}");
            }
        }

        _palettes.Sort((a, b) => StringComparer.OrdinalIgnoreCase.Compare(a.Name, b.Name));
    }

    private void FirstLoadPalettes(IWritableDirProvider storage)
    {
        storage.CreateDir(_palettesDir);
        storage.CreateDir(_entityPalettesDir);
        // var palettesDir = storage.OpenSubdirectory(_palettesDir);
        // using var stream = storage.Open(_entityPalettesDir, FileMode.CreateNew);

        // ... load default palettes from the resources
        // ... write default palettes to the stream
        // ???
        // Profit
    }

    private void UpdateButtonStates()
    {
        if (_window == null || _window.Disposed)
            return;

        var hasPalette = _selectedPalette != null;
        var hasEntries = _selectedPalette?.Entries.Count > 0;

        _window.DeletePaletteButton.Disabled = !hasPalette;
        _window.RenamePaletteButton.Disabled = !hasPalette;
        _window.ExportButton.Disabled = !hasPalette;
        _window.AddEntryButton.Disabled = !hasPalette;
        _window.PickEntryButton.Disabled = !hasPalette;
        _window.RemoveEntryButton.Disabled = !hasPalette || !hasEntries;
    }

    private void SavePaletteToFile(EntityPalette palette)
    {
        var storage = _resourceManager.UserData;
        var entityPalettesDir = storage.OpenSubdirectory(_entityPalettesDir);

        try
        {
            var rootNode = _serializationManager.WriteValue(palette, notNullableOverride: true).ToYamlNode();
            var yamlStream = new YamlStream();

            yamlStream.Add(new YamlDocument(rootNode));

            using var stream = entityPalettesDir.Open(new ResPath($"/{palette.Id}.yaml"), FileMode.Create, FileAccess.Write, FileShare.None);
            using StreamWriter writer = new(stream);

            yamlStream.Save(writer, false);
        }
        catch (Exception e)
        {
            _logger.Error($"Failed to save entity palette {palette.Name} - {palette.Id}: {e}");
        }
    }

    private void DeletePaletteFile(EntityPalette palette)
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
        }
    }

    private void SelectPalette(EntityPalette palette)
    {
        _selectedPalette = palette;
        _window?.SetEntries(GetPrototypes(_window.SearchBar.Text, palette.Entries));
        UpdateButtonStates();
    }

    private void UpdateEntityDirectionLabel()
    {
        if (_window == null || _window.Disposed)
            return;

        _window.RotationLabel.Text = _placement.Direction.ToString();
    }

    private void OnDirectionChanged(object? sender, EventArgs e)
    {
        UpdateEntityDirectionLabel();
    }

    private void ClearSelection(object? sender, EventArgs e)
    {
        if (_window == null || _window.Disposed)
            return;

        if (_window.SelectedEntryButton is not null)
        {
            _window.SelectedEntryButton.ActualButton.Pressed = false;
            _window.SelectedEntryButton = null;
        }

        _window.EraseButton.Pressed = false;
    }

    private void EnsureWindow()
    {
        if (_window is { Disposed: false })
            return;

        _window = UIManager.CreateWindow<EntityPaletteWindow>();

        _window.EraseButton.Pressed = _placement.Eraser;
        _window.ReplaceButton.Pressed = _placement.Replacement;
        _window.EraseButton.OnToggled += SetEraseMode;
        _window.ReplaceButton.OnToggled += SetReplaceMode;
        _window.OnPaletteSelected += SelectPalette;
        _window.OnPrototypeToggled += TogglePrototype;
        _window.OnPrototypeSelected += SelectPrototype;
        _window.OnPrototypeDeselected += () => _placement.Clear();
        _window.SearchBar.OnTextChanged += OnEntitySearchChanged;
        _window.AddEntryButton.OnToggled += TogglePrototypeSelection;
        _window.RemoveEntryButton.OnPressed += RemoveEntryFromPalette;
        _window.CreatePaletteButton.OnPressed += OnCreatePalettePressed;
        _window.RenamePaletteButton.OnPressed += OnRenamePalettePressed;
        _window.DeletePaletteButton.OnPressed += DeletePalette;
        _window.PickEntryButton.OnToggled += TogglePickMode;
        _window.ImportButton.OnPressed += _ => ImportPalette();
        _window.ExportButton.OnPressed += _ => ExportPalette();
        _window.OverrideMenu.OnItemSelected += SelectOverrideMode;
        _window.SetPalettes(_palettes);
    }

    private void SelectOverrideMode(OptionButton.ItemSelectedEventArgs args)
    {
        if (_window == null || _window.Disposed)
            return;

        _window.OverrideMenu.SelectId(args.Id);
        _cfg.SetCVar(CVars.EntitySpawnOverrideMode, args.Id);
        _cfg.SaveToFile();

        if(_placement.CurrentMode != null)
        {
            var placementInfo = new PlacementInformation()
            {
                PlacementOption = _placement.AllModeNames[args.Id],
                EntityType = _placement.CurrentPermission!.EntityType,
                Range = 2,
                IsTile = _placement.CurrentPermission.IsTile
            };

            _placement.Clear();
            _placement.BeginPlacing(placementInfo);
        }
    }

    private async Task ImportPalette()
    {
        if (_window == null || _window.Disposed)
            return;

        await using var file =
            await _dialogManager.OpenFile(
                new FileDialogFilters(
                    new FileDialogFilters.Group("yml"),
                    new FileDialogFilters.Group("*")
                    ),
                FileAccess.Read);

        if (file == null)
            return;

        EntityPalette? palette = null;
        YamlStream yaml = new YamlStream();
        try
        {
            var reader = new StreamReader(file);
            yaml.Load(reader);

            palette = _serializationManager.Read<EntityPalette>(yaml.Documents[0].RootNode.ToDataNode(), notNullableOverride: true);

            _palettes.Add(palette);
            _window.SetPalettes(_palettes);
        }
        catch (Exception ex)
        {
            _logger.Error($"Error when importing palette: {ex}");
        }

        if(palette != null)
            SavePaletteToFile(palette);
    }

    private async Task ExportPalette()
    {
        if (_window == null || _window.Disposed)
            return;

        if (_selectedPalette == null)
            return;

        var file = await _dialogManager.SaveFile(
            new FileDialogFilters(
                new FileDialogFilters.Group("yml"),
                new FileDialogFilters.Group("*")
                ));

        if (file == null)
            return;

        var yamlStream = new YamlStream();
        try
        {
            var rootNode = _serializationManager.WriteValue(_selectedPalette!, notNullableOverride: true).ToYamlNode();

            yamlStream.Add(new YamlDocument(rootNode));

            using StreamWriter writer = new(file.Value.fileStream);

            yamlStream.Save(writer, false);
        }
        catch (Exception ex)
        {
            _logger.Error($"Error when exporting palette: {ex}");
        }
    }

    private void TogglePickMode(ButtonToggledEventArgs args)
    {
        if (args.Pressed)
            StartPicking();
        else
            StopPicking();
    }

    private void StartPicking()
    {
        _placement.Clear();
        _mappingPicker.Activate();
        _mappingPicker.OnPrototypeSelected += Pick;
    }

    private void Pick(EntityPrototype prototype)
    {
        if (_selectedPalette == null)
            return;

        if (!_selectedPalette.Entries.Select(e => e.PrototypeId).Contains(prototype.ID))
            _selectedPalette.Entries.Add(new() { PrototypeId = prototype.ID });

        SavePaletteToFile(_selectedPalette);
        UpdatePrototypeMenu();
    }

    private void StopPicking()
    {
        _mappingPicker.OnPrototypeSelected -= Pick;

        if (_mappingPicker.IsActive)
            _mappingPicker.Deactivate();
    }

    private void RemoveEntryFromPalette(ButtonEventArgs args)
    {
        if (_window == null || _window.Disposed)
            return;

        if (_window.SelectedEntryButton != null)
        {
            RemoveEntryFromPalette(_window.SelectedEntryButton.Prototype);
            _window.SelectedEntryButton = null;
        }
    }

    private void SetEraseMode(ButtonToggledEventArgs args)
    {
        _placement.Clear();

        bool toggleNeeded = args.Pressed ^ _placement.Eraser;

        if (toggleNeeded)
            _placement.ToggleEraser();

        args.Button.Pressed = _placement.Eraser;
    }

    private void SetReplaceMode(ButtonToggledEventArgs args)
    {
        _placement.Replacement = args.Pressed;
    }

    private void OnCreatePalettePressed(BaseButton.ButtonEventArgs args)
    {
        if (_window == null || _window.Disposed)
            return;

        var dialog = UIManager.CreateWindow<TextInputDialog>();

        dialog.OnConfirmed += CreatePalette;

        dialog.ShowDialog(
            _loc.GetString("entity-palette-name-title")
            );
    }

    private void CreatePalette(string name)
    {
        if (_window == null || _window.Disposed)
            return;

        var palette = new EntityPalette
        {
            Id = Guid.NewGuid().ToString("N"),
            Name = name,
            Entries = new()
        };

        _palettes.Add(palette);
        _selectedPalette = palette;
        SavePaletteToFile(palette);
        _window.SetPalettes(_palettes, palette);
        SelectPalette(palette);
    }

    private void OnRenamePalettePressed(BaseButton.ButtonEventArgs args)
    {
        if (_window == null || _window.Disposed)
            return;

        var dialog = UIManager.CreateWindow<TextInputDialog>();

        dialog.OnConfirmed += RenamePalette;

        dialog.ShowDialog(
            _loc.GetString("entity-palette-name-title"),
            _selectedPalette?.Name ?? string.Empty
            );
    }

    private void RenamePalette(string name)
    {
        if (_window == null || _window.Disposed)
            return;

        if (_selectedPalette == null)
            return;

        _selectedPalette.Name = name;
        SavePaletteToFile(_selectedPalette);
        _window.SetPalettes(_palettes, _selectedPalette);
    }

    private void DeletePalette(BaseButton.ButtonEventArgs args)
    {
        if (_window == null || _window.Disposed)
            return;

        if (_selectedPalette == null)
            return;

        _palettes.Remove(_selectedPalette);

        DeletePaletteFile(_selectedPalette);

        _selectedPalette = null;
        _window.SetPalettes(_palettes);
        _window.ClearProtottypesMenu();
    }

    private void RemoveEntryFromPalette(EntityPrototype prototype)
    {
        if(_window == null || _window.Disposed)
            return;

        if (_selectedPalette == null)
            return;

        _selectedPalette.Entries.RemoveAll(e => e.PrototypeId == prototype.ID);
        SavePaletteToFile(_selectedPalette);
        UpdatePrototypeMenu();
    }

    private void SelectPrototype(EntityPrototype prototype)
    {
        if (_window == null || _window.Disposed)
            return;

        var overrideMode = _placement.AllModeNames[_window.OverrideMenu.SelectedId];

        var spawnableObject = new PlacementInformation()
        {
            PlacementOption = overrideMode != PlacementSystem.DefaultModeName
                                ? overrideMode : prototype.PlacementMode,
            EntityType = prototype.ID,
            Range = 2,
            IsTile = false
        };

        _placement.BeginPlacing(spawnableObject);
    }

    private void TogglePrototype(EntityPrototype prototype, bool selected)
    {
        if (_selectedPalette == null)
            return;

        if (selected)
            _selectedPalette.Entries.Add(new() { PrototypeId = prototype.ID });
        else
            _selectedPalette.Entries.RemoveAll(e => e.PrototypeId == prototype.ID);
    }

    private void TogglePrototypeSelection(BaseButton.ButtonToggledEventArgs args)
    {
        UpdatePrototypeMenu();
    }

    private void OnEntitySearchChanged(LineEditEventArgs args)
    {
        _placement.Clear();

        UpdatePrototypeMenu();
    }

    private void UpdatePrototypeMenu()
    {
        if (_window == null || _window.Disposed)
            return;

        if (_selectedPalette is not { } palette)
            return;

        if (_window.AddEntryButton.Pressed)
        {
            _window?.SetPrototypes(
                GetPrototypes(_window.SearchBar.Text)
                    .Select(c => c.Prototype),
                palette.Entries
                    .Select(e => e.PrototypeId));
        }
        else
        {
            _window?.SetEntries(GetPrototypes(_window.SearchBar.Text, palette.Entries));
            SavePaletteToFile(palette);
        }

        UpdateButtonStates();
    }

    private List<PrototypeWithModifiers> GetPrototypes(string? search = null, List<EntityPaletteEntry>? entries = null)
    {
        var result = new List<PrototypeWithModifiers>();

        foreach (var prototype in _prototype.EnumeratePrototypes<EntityPrototype>())
        {
            if (prototype.Abstract)
                continue;

            if (prototype.HideSpawnMenu)
                continue;

            if (search is not null && !DoesEntityMatchSearch(prototype, search))
                continue;

            if (entries is not null && !entries.Select(e => e.PrototypeId).Contains(prototype.ID))
                continue;

            result.Add(new(prototype));
        }

        result.Sort((a, b) =>
        {
            var namesComparation = string.Compare(a.Prototype.Name, b.Prototype.Name, StringComparison.Ordinal);
            if (namesComparation == 0)
                return string.Compare(a.Prototype.EditorSuffix, b.Prototype.EditorSuffix, StringComparison.Ordinal);
            return namesComparation;
        });

        return result;
    }

    private static bool DoesEntityMatchSearch(EntityPrototype prototype, string searchStr)
    {
        if (string.IsNullOrEmpty(searchStr))
            return true;

        if (prototype.ID.Contains(searchStr, StringComparison.InvariantCultureIgnoreCase))
            return true;

        if (prototype.EditorSuffix != null &&
            prototype.EditorSuffix.Contains(searchStr, StringComparison.InvariantCultureIgnoreCase))
            return true;

        if (string.IsNullOrEmpty(prototype.Name))
            return false;

        if (prototype.Name.Contains(searchStr, StringComparison.InvariantCultureIgnoreCase))
            return true;

        return false;
    }

    public void ToggleWindow()
    {
        EnsureWindow();

        if (_window!.IsOpen)
        {
            _window.Close();
        }
        else
        {
            _window.Open();
            UpdateEntityDirectionLabel();
        }
    }

    public void OnSystemLoaded(PlacementSystem system)
    {
        system.DirectionChanged += OnDirectionChanged;
        system.PlacementChanged += ClearSelection;
    }

    public void OnSystemUnloaded(PlacementSystem system)
    {
        system.DirectionChanged -= OnDirectionChanged;
        system.PlacementChanged += ClearSelection;
    }

    private void OnPickerActiveChanged(object? sender, EventArgs e)
    {
        if (sender is not MappingPickerSystem { } picker)
            return;

        if (!picker.IsActive)
        {
            StopPicking();
            _window.PickEntryButton.Pressed = false;
        }
    }

    public void OnSystemLoaded(MappingPickerSystem system)
    {
        system.OnActiveChanged += OnPickerActiveChanged;
    }


    public void OnSystemUnloaded(MappingPickerSystem system)
    {
        system.OnActiveChanged += OnPickerActiveChanged;
    }
}

[DataDefinition]
public sealed partial class EntityPalette
{
    [DataField("id", required: true)]
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    [DataField("name", required: true)]
    public string Name { get; set; } = string.Empty;

    [DataField("Entries", required: true)]
    public List<EntityPaletteEntry> Entries { get; set; } = new();
}

[DataDefinition]
public sealed partial class EntityPaletteEntry
{
    [DataField("prototypeId", required: true)]
    public EntProtoId PrototypeId { get; set; }
}

public sealed partial class PrototypeWithModifiers
{
    public PrototypeWithModifiers(EntityPrototype prototype)
    {
        Prototype = prototype;
    }

    public EntityPrototype Prototype { get; init; }

    // Modifiers
}
