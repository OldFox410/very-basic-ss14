using Robust.Client.Placement;
using Robust.Client.UserInterface.Controls;
using Robust.Shared;
using Robust.Shared.Enums;
using Robust.Shared.Prototypes;
using static Robust.Client.UserInterface.Controls.BaseButton;

namespace Content.Client.UserInterface.Systems.MappingPalette.EntityPalette;

public partial class EntityPaletteUIController
{
    private bool _suppressPlacementChanged = false;

    private void SuppressPlacementChanged(Action action)
    {
        _suppressPlacementChanged = true;
        try
        {
            action();
        }
        finally
        {
            _suppressPlacementChanged = false;
        }
    }

    private void SelectOverrideMode(OptionButton.ItemSelectedEventArgs args)
    {
        if (_window == null || _window.Disposed)
            return;

        _window.OverrideMenu.SelectId(args.Id);
        _cfg.SetCVar(CVars.EntitySpawnOverrideMode, args.Id);
        _cfg.SaveToFile();

        if (_placement.CurrentMode != null
            && _placement.CurrentPermission != null)
        {
            var overrideMode = _placement.AllModeNames[args.Id];
            var oldPermission = _placement.CurrentPermission;

            var placementMode = overrideMode == PlacementSystem.DefaultModeName
                ? _placement.CurrentPrototype?.PlacementMode
                : overrideMode;

            if (placementMode == null)
                return;

            var placementInfo = new PlacementInformation()
            {
                PlacementOption = placementMode,
                EntityType = oldPermission.EntityType,
                Range = oldPermission.Range,
                IsTile = oldPermission.IsTile,
                MobUid = oldPermission.MobUid,
                TileType = oldPermission.TileType,
                Uses = oldPermission.Uses,
                UseEditorContext = oldPermission.UseEditorContext
            };



            SuppressPlacementChanged(() =>
            {
                _placement.Clear();
                _placement.BeginPlacing(placementInfo);
            });
        }
    }


    private void SetEraseMode(ButtonToggledEventArgs args)
    {
        if (CurrentState.Any(PaletteUIState.ImExporting | PaletteUIState.Selecting))
            return;

        if (CurrentState.All(PaletteUIState.Picking))
            StopPicking();

        bool toggleNeeded = args.Pressed ^ _placement.Eraser;

        _placement.Clear();

        if (toggleNeeded)
            _placement.ToggleEraser();

        args.Button.Pressed = _placement.Eraser;

        if (_placement.Eraser)
            CurrentState = PaletteUIState.Placing;
        else
            CurrentState = PaletteUIState.Default;
    }

    private void SetReplaceMode(ButtonToggledEventArgs args)
    {
        _placement.Replacement = args.Pressed;
    }


    private void OnPrototypeSelected(EntityPrototype prototype, bool enabled)
    {
        if (enabled)
        {
            StartPlacingPrototype(prototype);
        }
        else
        {
            StopPlacing(true);
        }
    }

    private void StartPlacingPrototype(EntityPrototype prototype)
    {
        if (_window == null || _window.Disposed)
            return;

        if (CurrentState.Any(PaletteUIState.ImExporting | PaletteUIState.Selecting))
            return;

        if (CurrentState.All(PaletteUIState.Picking))
            StopPicking();

        var overrideMode = _placement.AllModeNames[_window.OverrideMenu.SelectedId];

        var spawnableObject = new PlacementInformation()
        {
            PlacementOption = overrideMode != PlacementSystem.DefaultModeName
                                ? overrideMode : prototype.PlacementMode,
            EntityType = prototype.ID,
            Range = 2, // For some reason EntitySpawningUIController uses it. I have no idea why. I'm afraid to do it differently.
            IsTile = false
        };

        SuppressPlacementChanged(() =>
        {
            _placement.BeginPlacing(spawnableObject);
        });
        CurrentState = PaletteUIState.Placing;
    }

    private void OnPlacementChanged(object? sender, EventArgs e)
    {
        if (!_suppressPlacementChanged)
            StopPlacing();
    }

    private void StopPlacing(bool andClear = false)
    {
        if (_window == null || _window.Disposed)
            return;

        if (!CurrentState.All(PaletteUIState.Placing))
            return;


        if (_window.SelectedEntryButton != null)
        {
            _window.SelectedEntryButton.ActualButton.Pressed = false;
            _window.SelectedEntryButton = null;
        }

        _window.EraseButton.Pressed = false;

        if (andClear)
        {
            SuppressPlacementChanged(() =>
            {
                _placement.Clear();
            });
        }

        CurrentState = PaletteUIState.Default;
    }

    private void UpdateEntityDirectionLabel()
    {
        if (_window == null || _window.Disposed)
            return;

        _window.RotationLabel.Text = _placement.Direction.ToString();
    }
}
