using Robust.Client.GameObjects;
using Robust.Client.Input;
using Robust.Client.Placement;
using Robust.Shared.Input;
using Robust.Shared.Input.Binding;
using Robust.Shared.Prototypes;

namespace Content.Client.Mapping;

public sealed partial class MappingPickerSystem : EntitySystem
{
    private bool _isActive;
    public bool IsActive
    {
        get => _isActive;
        private set
        {
            if (_isActive == value)
                return;

            _isActive = value;
            OnActiveChanged?.Invoke(this, EventArgs.Empty);

            SwitchEditorContext(_isActive);
        }
    }

    [Dependency] private IInputManager _inputManager = default!;
    [Dependency] private InputSystem _inputSystem = default!;

    public event Action<EntityPrototype>? OnPrototypeSelected;
    public event Action<EntityUid>? OnEntitySelected;

    public event EventHandler? OnActiveChanged;

    public override void Initialize()
    {
        base.Initialize();

        CommandBinds.Builder
            .Bind(EngineKeyFunctions.EditorPlaceObject, new PointerStateInputCmdHandler(
                (session, coords, entId) =>
                {
                    if (!IsActive)
                        return false;

                    if (entId.IsValid()
                        && TryComp(entId, out MetaDataComponent? metaData)
                        && !metaData.EntityDeleted)
                    {
                        OnEntitySelected?.Invoke(entId);

                        if (metaData.EntityPrototype == null || metaData.EntityPrototype.Abstract)
                            return false;

                        if (metaData.EntityPrototype.HideSpawnMenu)
                            return false;

                        OnPrototypeSelected?.Invoke(metaData.EntityPrototype);
                    }

                    return true;
                },
                (session, coords, entId) =>
                {
                    if (!IsActive)
                        return false;

                    return true;
                }, true))
            .BindBefore(EngineKeyFunctions.EditorCancelPlace, InputCmdHandler.FromDelegate(session =>
            {
                if (IsActive)
                    IsActive = false;
            }, outsidePrediction: true), typeof(PlacementSystem))
            .Register<MappingPickerSystem>();
    }

    private void SwitchEditorContext(bool enabled)
    {
        if (enabled)
        {
            _inputManager.Contexts.SetActiveContext("editor");
        }
        else
        {
            _inputSystem.SetEntityContextActive();
        }
    }

    public void Activate()
    {
        IsActive = true;
    }

    public void Deactivate()
    {
        IsActive = false;
    }

    public void ToggleActive()
    {
        if (IsActive)
            Deactivate();
        else
            Activate();
    }

    public override void Shutdown()
    {
        base.Shutdown();
        CommandBinds.Unregister<MappingPickerSystem>();
    }
}
