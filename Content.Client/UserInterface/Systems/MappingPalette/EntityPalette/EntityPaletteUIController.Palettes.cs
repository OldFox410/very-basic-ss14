using Content.Client.UserInterface.Controls;
using static Robust.Client.UserInterface.Controls.BaseButton;

namespace Content.Client.UserInterface.Systems.MappingPalette.EntityPalette;

public partial class EntityPaletteUIController
{
    private void UpdatePaletteMenu(bool recursive = true)
    {
        if (_window == null || _window.Disposed || !_window.IsOpen)
            return;

        _window.SetPalettes(_palettes, _selectedPalette, _currentState.Any(PaletteUIState.ImExporting | PaletteUIState.Selecting | PaletteUIState.PaletteChanging));
        if (recursive)
            UpdatePrototypeMenu();
        UpdateButtonStates();
    }

    private void OnPaletteSelected(EntityPalette palette)
    {
        _selectedPalette = palette;
        UpdatePrototypeMenu();
        UpdateButtonStates();
    }

    // TODO: Join with Rename
    private void OnCreatePalettePressed(ButtonEventArgs args)
    {
        if (_window == null || _window.Disposed)
            return;

        if (!CurrentState.All(PaletteUIState.Default))
            return;

        CurrentState = PaletteUIState.PaletteChanging;

        var dialog = UIManager.CreateWindow<TextInputDialog>();

        dialog.OnConfirmed += CreatePalette;
        dialog.OnClose += () =>
        {
            CurrentState = PaletteUIState.Default;
            UpdatePaletteMenu();
        };

        UpdatePaletteMenu();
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
            Name = name
        };

        _palettes.Add(palette);
        SavePaletteToUserStorage(palette);
        _selectedPalette = palette;

        UpdatePaletteMenu();
    }

    private void OnRenamePalettePressed(ButtonEventArgs args)
    {
        if (_window == null || _window.Disposed)
            return;

        if (!CurrentState.All(PaletteUIState.Default))
            return;

        CurrentState = PaletteUIState.PaletteChanging;

        var dialog = UIManager.CreateWindow<TextInputDialog>();

        dialog.OnConfirmed += RenamePalette;
        dialog.OnClose += () =>
        {
            CurrentState = PaletteUIState.Default;
            UpdatePaletteMenu();
        };

        UpdatePaletteMenu();
        dialog.ShowDialog(
            _loc.GetString("entity-palette-name-title"),
            _selectedPalette?.Name ?? string.Empty
            );
    }

    private void RenamePalette(string name)
    {
        if (_window == null || _window.Disposed)
            return;

        if (_selectedPalette == null || _selectedPalette.Name == name)
            return;

        _selectedPalette.Name = name;
        SavePaletteToUserStorage(_selectedPalette);
        UpdatePaletteMenu();
    }

    private void DeletePalette(ButtonEventArgs args)
    {
        if (_window == null || _window.Disposed)
            return;

        if (!CurrentState.All(PaletteUIState.Default))
            return;

        if (_selectedPalette == null)
            return;

        DeletePaletteFromUserStorage(_selectedPalette);
        _palettes.Remove(_selectedPalette);

        _selectedPalette = null;
        UpdatePaletteMenu();
        _window.ClearPrototypesMenu();
    }
}
