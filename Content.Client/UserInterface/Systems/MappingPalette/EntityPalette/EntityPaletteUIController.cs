using Content.Client.Mapping;
using Content.Client.UserInterface.Controls;
using Content.Client.UserInterface.Systems.MappingPalette.EntityPalette.Windows;
using Robust.Client.Placement;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controllers;
using Robust.Shared.Configuration;
using Robust.Shared.Prototypes;

namespace Content.Client.UserInterface.Systems.MappingPalette.EntityPalette;

public sealed partial class EntityPaletteUIController : UIController, IOnSystemChanged<PlacementSystem>, IOnSystemChanged<MappingPickerSystem>
{
    private EntityPaletteWindow? _window;
    private readonly List<EntityPalette> _palettes = new();
    private EntityPalette? _selectedPalette;

    [Dependency] private ILocalizationManager _loc = default!;

    [Dependency]
    private IConfigurationManager _cfg = default!;

    [UISystemDependency]
    private PlacementSystem _placement = default!;
    [Dependency]
    private ILogManager _logManager = default!;
    private ISawmill _logger = default!;

    private PaletteUIState _currentState = PaletteUIState.Default;
    private PaletteUIState CurrentState {
        get =>
            _currentState;
        set {
            _currentState = value;
            UpdateButtonStates();
        }
    }

    public override void Initialize()
    {
        _logger = _logManager.GetSawmill("entitypaletteuicontroller");
        LoadPalettes();
    }

    private void UpdateButtonStates()
    {
        if (_window == null || _window.Disposed)
            return;

        var currentState = this.CurrentState;

        if (_selectedPalette != null)
            currentState |= PaletteUIState.PaletteSelected;
        if (_selectedPalette?.Entries.Count > 0)
            currentState |= PaletteUIState.PaletteHasEntries;
        if (_window.SelectedEntryButton != null)
            currentState |= PaletteUIState.EntrySelected;

        // Palette management
        _window.CreatePaletteButton.Disabled = !currentState.All(PaletteUIState.Default);
        _window.RenamePaletteButton.Disabled = !currentState.All(PaletteUIState.Default | PaletteUIState.PaletteSelected);
        _window.DeletePaletteButton.Disabled = !currentState.All(PaletteUIState.Default | PaletteUIState.PaletteSelected);

        // Serialization
        _window.ImportButton.Disabled = !currentState.All(PaletteUIState.Default);
        _window.ExportButton.Disabled = !currentState.All(PaletteUIState.Default | PaletteUIState.PaletteHasEntries);

        // Entry management
        _window.AddEntryButton.Disabled = !(currentState.Any(PaletteUIState.Default | PaletteUIState.Selecting)
                                         && currentState.All(PaletteUIState.PaletteSelected));
        _window.PickEntryButton.Disabled = !(currentState.Any(PaletteUIState.Default | PaletteUIState.Picking)
                                          && currentState.All(PaletteUIState.PaletteSelected));
        _window.RemoveEntryButton.Disabled = !(currentState.Any(PaletteUIState.Placing)
                                            && currentState.All(PaletteUIState.PaletteSelected | PaletteUIState.EntrySelected));

        // Placement
        _window.EraseButton.Disabled = !(currentState.Any(PaletteUIState.Placing | PaletteUIState.Default));
    }

    private void OnDirectionChanged(object? sender, EventArgs e)
    {
        UpdateEntityDirectionLabel();
    }

    private void EnsureWindow()
    {
        if (_window is { Disposed: false })
            return;

        _window = UIManager.CreateWindow<EntityPaletteWindow>();

        // Placing values
        _window.EraseButton.Pressed = _placement.Eraser;
        _window.ReplaceButton.Pressed = _placement.Replacement;

        // Placing
        _window.EraseButton.OnToggled += SetEraseMode;
        _window.ReplaceButton.OnToggled += SetReplaceMode;
        _window.OverrideMenu.OnItemSelected += SelectOverrideMode;

        // Palettes
        _window.OnPaletteSelected += OnPaletteSelected;
        _window.CreatePaletteButton.OnPressed += OnCreatePalettePressed;
        _window.RenamePaletteButton.OnPressed += OnRenamePalettePressed;
        _window.DeletePaletteButton.OnPressed += DeletePalette;

        // Prototype placing
        _window.SearchBar.OnTextChanged += OnEntitySearchChanged;
        _window.OnPrototypeSelected += OnPrototypeSelected;

        // Palette filling
        _window.OnPrototypeToggled += TogglePrototypeSelection;
        _window.AddEntryButton.OnToggled += OnAddEntryToggled;
        _window.PickEntryButton.OnToggled += OnPickToggled;
        _window.RemoveEntryButton.OnPressed += RemoveEntryFromPalette;

        // Importing/Exporting
        _window.ImportButton.OnPressed += _ => ImportPalette();
        _window.ExportButton.OnPressed += _ => ExportPalette();

        // Search
        _window.ClearButton.OnPressed += args =>
        {
            _window.SearchBar.Text = string.Empty;
            UpdatePrototypeMenu();
        };

        _window.OnClose += OnClose;

        _window.SetPalettes(_palettes);
    }

    private void OnClose()
    {
        StopPicking();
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
            CurrentState = PaletteUIState.Default;
            UpdatePaletteMenu();
            UpdateEntityDirectionLabel();
        }
    }

    public void OnSystemLoaded(PlacementSystem system)
    {
        system.DirectionChanged += OnDirectionChanged;
        system.PlacementChanged += OnPlacementChanged;
    }

    public void OnSystemUnloaded(PlacementSystem system)
    {
        system.DirectionChanged -= OnDirectionChanged;
        system.PlacementChanged -= OnPlacementChanged;
    }
    public void OnSystemLoaded(MappingPickerSystem system)
    {
        system.OnActiveChanged += OnPickerActiveChanged;
    }
    public void OnSystemUnloaded(MappingPickerSystem system)
    {
        system.OnActiveChanged -= OnPickerActiveChanged;
    }
}

[DataDefinition]
public sealed partial class EntityPalette
{
    [DataField("id", required: true)]
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    [DataField("name", required: true)]
    public string Name { get; set; } = string.Empty;

    [DataField("entries", required: true)]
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

[Flags]
public enum PaletteUIState : uint
{
    None = 0b_0000_0000,
    Default = 0b_0000_0001,
    Placing = 0b_0000_0010,
    Picking = 0b_0000_0100,
    ImExporting = 0b_0000_1000,
    Selecting = 0b_0001_0000,
    PaletteChanging = 0b_0010_0000,
    PaletteSelected = 0b_0100_0000,
    PaletteHasEntries = 0b_1100_0000,
    EntrySelected = 0b_0001_0000_0000,
    PrototypesMenuEnabledAt = Default | Placing | Picking | Selecting,
    PrototypesMenuDisabledAt = ImExporting
}

public static class PaletteUIStateExtensions
{
    public static bool All(this PaletteUIState a, PaletteUIState b)
        => (a & b) == b;

    public static bool Any(this PaletteUIState a, PaletteUIState b)
        => (a & b) != PaletteUIState.None;

    public static bool Is(this PaletteUIState a, PaletteUIState b)
        => a == b;
}
