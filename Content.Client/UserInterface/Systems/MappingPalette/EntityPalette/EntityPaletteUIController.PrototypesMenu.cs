using Content.Client.Mapping;
using Robust.Client.UserInterface;
using Robust.Shared.Prototypes;
using System.Linq;
using static Robust.Client.UserInterface.Controls.BaseButton;
using static Robust.Client.UserInterface.Controls.LineEdit;

namespace Content.Client.UserInterface.Systems.MappingPalette.EntityPalette;

public partial class EntityPaletteUIController
{
    [UISystemDependency]
    private MappingPickerSystem _mappingPicker = default!;
    [Dependency]
    private IPrototypeManager _prototype = default!;

    private PrototypeMenuMode _currentPrototypeMenuMode = PrototypeMenuMode.Entries;

    #region Addition

    private void OnAddEntryToggled(ButtonToggledEventArgs args)
    {
        var mode = args.Pressed
            ? PrototypeMenuMode.Prototypes
            : PrototypeMenuMode.Entries;

        switch (mode)
        {
            case PrototypeMenuMode.Prototypes:
                currentStateProxy = PaletteUIState.Selecting;
                break;
            case PrototypeMenuMode.Entries:
                currentStateProxy = PaletteUIState.Default;
                break;
        }

        UpdatePaletteMenu(false);
        UpdatePrototypeMenu(mode);
    }

    private void UpdatePrototypeMenu(PrototypeMenuMode? mode = null)
    {
        if (!mode.HasValue)
            mode = _currentPrototypeMenuMode;
        else
            _currentPrototypeMenuMode = mode.Value;

        if (_window == null || _window.Disposed)
            return;

        if (_selectedPalette is not { } palette)
            return;

        switch (mode)
        {
            case PrototypeMenuMode.Entries:

                _window.SetEntries(GetPrototypes(_window.SearchBar.Text, palette.Entries),
                    !currentStateProxy.Any(
                        PaletteUIState.Default
                      | PaletteUIState.Placing
                      | PaletteUIState.Picking));
                SavePaletteToUserStorage(palette);

                break;
            case PrototypeMenuMode.Prototypes:

                _window.SetPrototypes(
                    GetPrototypes(_window.SearchBar.Text)
                        .Select(c => c.Prototype),
                    palette.Entries
                        .Select(e => e.PrototypeId),
                    !currentStateProxy.Any(PaletteUIState.Selecting));

                break;
            default:
                throw new InvalidOperationException(mode.ToString());
        }

        _window.AddEntryButton.Pressed = mode == PrototypeMenuMode.Prototypes;
        UpdateButtonStates();
    }

    private void TogglePrototypeSelection(EntityPrototype prototype, bool selected)
    {
        if (_selectedPalette == null)
            return;

        if (_currentPrototypeMenuMode != PrototypeMenuMode.Prototypes)
            return;

        if (selected)
            _selectedPalette.Entries.Add(new() { PrototypeId = prototype.ID });
        else
            _selectedPalette.Entries.RemoveAll(e => e.PrototypeId == prototype.ID);
    }

    #endregion

    private void RemoveEntryFromPalette(ButtonEventArgs args)
    {
        if (_window == null || _window.Disposed)
            return;

        if (!currentStateProxy.All(PaletteUIState.Placing))
            return;

        if (_window.SelectedEntryButton != null)
        {
            RemoveEntryFromPalette(_window.SelectedEntryButton.Prototype);
            _window.SelectedEntryButton = null;
        }

        StopPlacing(andClear: true);
    }

    private void RemoveEntryFromPalette(EntityPrototype prototype)
    {
        if (_window == null || _window.Disposed)
            return;

        if (_selectedPalette == null)
            return;

        _selectedPalette.Entries.RemoveAll(e => e.PrototypeId == prototype.ID);
        SavePaletteToUserStorage(_selectedPalette);
        UpdatePrototypeMenu();
    }

    #region Search

    private void OnEntitySearchChanged(LineEditEventArgs args)
    {
        _placement.Clear();

        UpdatePrototypeMenu();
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

    #endregion

    #region Picking

    private void OnPickToggled(ButtonToggledEventArgs args)
    {
        if (args.Pressed)
            StartPicking();
        else
            StopPicking();
    }

    private void StartPicking()
    {
        if (!currentStateProxy.Any(PaletteUIState.Default | PaletteUIState.Picking))
            return;

        UpdatePrototypeMenu(PrototypeMenuMode.Entries);
        _placement.Clear();
        _mappingPicker.Activate();
        _mappingPicker.OnPrototypeSelected += Pick;

        currentStateProxy = PaletteUIState.Picking;
    }

    private void Pick(EntityPrototype prototype)
    {
        if (_selectedPalette == null)
            return;

        if (!_selectedPalette.Entries.Select(e => e.PrototypeId).Contains(prototype.ID))
            _selectedPalette.Entries.Add(new() { PrototypeId = prototype.ID });

        SavePaletteToUserStorage(_selectedPalette);
        UpdatePrototypeMenu();
    }

    private void StopPicking()
    {
        if (!currentStateProxy.Any(PaletteUIState.Picking))
            return;

        _mappingPicker.OnPrototypeSelected -= Pick;
        _mappingPicker.Deactivate();

        if (_window != null && !_window.Disposed)
            _window.PickEntryButton.Pressed = false;

        currentStateProxy = PaletteUIState.Default;
    }

    private void OnPickerActiveChanged(object? sender, EventArgs e)
    {
        if (sender is not MappingPickerSystem { } picker)
            return;

        if (!picker.IsActive && currentStateProxy.Any(PaletteUIState.Picking))
        {
            StopPicking();
        }
    }

    #endregion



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

}

public enum PrototypeMenuMode
{
    Prototypes,
    Entries
}
