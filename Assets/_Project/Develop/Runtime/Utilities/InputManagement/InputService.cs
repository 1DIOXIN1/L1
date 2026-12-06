using System;
using UnityEngine;

namespace _Project.Develop.Runtime.Utilities.InputManagement
{
    public interface IInputService
    {
        event Action SelectFirstMode;
        event Action SelectSecondMode;
        event Action ConfirmPressed;
        event Action InteractPressed;
        event Action ResetPressed;
        event Action<char> CharEntered;
        event Action<Vector3> Move;
        event Action Shoot;
        event Action Reload;
        event Action ToggleStunGun;
        event Action UseGadget;
        event Action Jump;
        event Action Crouch;
        event Action PhonePressed;
        event Action WorkbenchClosePressed;

        bool MedkitPressed { get; }
        bool EnergyDrinkPressed { get; }
        bool EmpPressed { get; }
        bool EmpReleased { get; }
        bool EmpHeld { get; }

        float LeanInput { get; }
        bool IsShootHeld { get; }
        bool IsAimHeld { get; }
        bool IsArsenalHeld { get; }
        bool IsSprintHeld { get; }
        Vector2 LookDelta { get; }
        InputContext CurrentContext { get; }

        void Update(float deltaTime);
        void SetContext(InputContext context);
    }
}
