using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
/// <summary>
/// do something based on input type
/// </summary>
public class InputChangedCaller : MonoBehaviour
{
    public UnityEvent onKeyboardEvent;
    public UnityEvent onGamepadEvent;


    // SUBSCRIBE / UNSUBSCRIBE TO INPUT TYPE CHANGES
    void OnEnable()
    {
        InputManager.Instance.OnInputTypeChanged += on_input_changed;

        // Initial switch based on current input type
        on_input_changed(InputManager.Instance.CurrentInputType);
    }
    void OnDisable()
    {
        // Unsubscribe from input type change event
        InputManager.Instance.OnInputTypeChanged -= on_input_changed;
    }

    // METHOD TO SWITCH FEEDBACK BASED ON INPUT TYPE
    private void on_input_changed(string input_type)
    {
        if (input_type == "keyboard") { onKeyboardEvent?.Invoke(); }
        else if (input_type == "gamepad") { onGamepadEvent?.Invoke(); }
    }
}