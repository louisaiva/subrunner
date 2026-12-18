using UnityEngine;

[RequireComponent(typeof(UI_CycleButtonOnEnter))]
public class UI_InputCycler : InputFeedback
{
    [Header("UI Button Feedback")]
    private UI_CycleButtonOnEnter _cycle;
    private UI_CycleButtonOnEnter cycle
    {
        get
        {
            if (_cycle != null) { return _cycle; }
            _cycle = GetComponent<UI_CycleButtonOnEnter>();
            return _cycle;
        }
    }

    [Header("UI_CycleInputController")]
    public int on_reset_cycle_index_to_switch = 0;
    public bool on_reset_even_if_disabled = false;
    public int on_input_cycle_index_to_switch = 1;
    public bool on_input_even_if_disabled = false;

    public override void OnInput()
    {
        base.OnInput();
        if (cycle == null) { return; }
        cycle.SwitchAndFireEvent(on_input_cycle_index_to_switch, even_if_disabled: on_input_even_if_disabled);
    }
    public override void OnReset()
    {
        base.OnReset();
        if (cycle == null) { return; }
        cycle.SwitchAndFireEvent(on_reset_cycle_index_to_switch, even_if_disabled: on_reset_even_if_disabled);
    }
}