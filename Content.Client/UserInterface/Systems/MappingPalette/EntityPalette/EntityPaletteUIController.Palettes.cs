using Content.Client.UserInterface.Controls;
using System;
using System.Collections.Generic;
using System.Text;
using static Robust.Client.UserInterface.Controls.BaseButton;

namespace Content.Client.UserInterface.Systems.MappingPalette.EntityPalette;

public partial class EntityPaletteUIController
{
    private void UpdatePaletteMenu(bool recursive = true)
    {
        if (_window == null || _window.Disposed)
            return;

        _window.SetPalettes(_palettes, _selectedPalette, _currentState.Any(PaletteUIState.ImExpoting | PaletteUIState.Selecting | PaletteUIState.PaletteChanging));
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

    private void OnCreatePalettePressed(ButtonEventArgs args)
    {
        if (_window == null || _window.Disposed)
            return;

        if (!currentStateProxy.All(PaletteUIState.Default))
            return;

        currentStateProxy = PaletteUIState.PaletteChanging;

        var dialog = UIManager.CreateWindow<TextInputDialog>();

        dialog.OnConfirmed += CreatePalette;
        dialog.OnClose += () =>
        {
            currentStateProxy = PaletteUIState.Default;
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
            Id = Guid.NewGuid().ToString("N"),
            Name = name,
            Entries = new()
        };

        _palettes.Add(palette);
        _selectedPalette = palette;
        SavePaletteToUserStorage(palette);

        UpdatePaletteMenu();
    }

    private void OnRenamePalettePressed(ButtonEventArgs args)
    {
        if (_window == null || _window.Disposed)
            return;

        if (!currentStateProxy.All(PaletteUIState.Default))
            return;

        currentStateProxy = PaletteUIState.PaletteChanging;

        var dialog = UIManager.CreateWindow<TextInputDialog>();

        dialog.OnConfirmed += RenamePalette;
        dialog.OnClose += () =>
        {
            currentStateProxy = PaletteUIState.Default;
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

        if (_selectedPalette == null)
            return;

        _selectedPalette.Name = name;
        SavePaletteToUserStorage(_selectedPalette);
        UpdatePaletteMenu();
    }

    private void DeletePalette(ButtonEventArgs args)
    {
        if (_window == null || _window.Disposed)
            return;

        if (_selectedPalette == null)
            return;

        _palettes.Remove(_selectedPalette);

        DeletePaletteFromUserStorage(_selectedPalette);

        _selectedPalette = null;
        UpdatePaletteMenu();
        _window.ClearProtottypesMenu();
    }
}
