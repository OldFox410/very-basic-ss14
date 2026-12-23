using Robust.Client.Placement;
using Robust.Client.UserInterface.Controls;
using Robust.Shared;
using Robust.Shared.Enums;
using Robust.Shared.Prototypes;
using static Robust.Client.UserInterface.Controls.BaseButton;

namespace Content.Client.UserInterface.Systems.MappingPalette.EntityPalette;

public partial class EntityPaletteUIController
{
    private void SelectOverrideMode(OptionButton.ItemSelectedEventArgs args)
    {
        if (_window == null || _window.Disposed)
            return;

        _window.OverrideMenu.SelectId(args.Id);
        _cfg.SetCVar(CVars.EntitySpawnOverrideMode, args.Id);
        _cfg.SaveToFile();

        if (_placement.CurrentMode != null)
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


    private void SetEraseMode(ButtonToggledEventArgs args)
    {
        if (currentStateProxy.Any(PaletteUIState.ImExpoting | PaletteUIState.Selecting))
            return;

        if (currentStateProxy.All(PaletteUIState.Picking))
            StopPicking();

        _placement.Clear();

        bool toggleNeeded = args.Pressed ^ _placement.Eraser;

        if (toggleNeeded)
            _placement.ToggleEraser();

        args.Button.Pressed = _placement.Eraser;

        currentStateProxy = PaletteUIState.Placing;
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
            StopPlacing();
        }
    }

    private void StartPlacingPrototype(EntityPrototype prototype)
    {
        if (_window == null || _window.Disposed)
            return;

        if (currentStateProxy.Any(PaletteUIState.ImExpoting | PaletteUIState.Selecting))
            return;

        if (currentStateProxy.All(PaletteUIState.Picking))
            StopPicking();

        var overrideMode = _placement.AllModeNames[_window.OverrideMenu.SelectedId];

        var spawnableObject = new PlacementInformation()
        {
            PlacementOption = overrideMode != PlacementSystem.DefaultModeName
                                ? overrideMode : prototype.PlacementMode,
            EntityType = prototype.ID,
            Range = 2,
            IsTile = false
        };

        _currentState = PaletteUIState.Default;
        _placement.BeginPlacing(spawnableObject);
        currentStateProxy = PaletteUIState.Placing;
    }

    private void OnPlacementChanged(object? sender, EventArgs e)
    {
        StopPlacing();
    }

    private void StopPlacing(bool andClear = false)
    {
        if (_window == null || _window.Disposed)
            return;

        if (!currentStateProxy.All(PaletteUIState.Placing))
            return;


        if (_window.SelectedEntryButton != null)
        {
            _window.SelectedEntryButton.ActualButton.Pressed = false;
            _window.SelectedEntryButton = null;
        }

        _window.EraseButton.Pressed = false;

        if (andClear)
            _placement.Clear();

        currentStateProxy = PaletteUIState.Default;
    }

    private void UpdateEntityDirectionLabel()
    {
        if (_window == null || _window.Disposed)
            return;

        _window.RotationLabel.Text = _placement.Direction.ToString();
    }
}
