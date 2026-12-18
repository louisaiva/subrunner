using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Difference with UI_CycleButton is that events are fired when ENTERING
/// a cycle step instead of when EXITING one
/// </summary>
public class UI_CycleButtonOnEnter : UI_Button, Colorant, Descriptable
{
    [SerializeField] protected Image btn_icon;

    [Header("Cycle Settings")]
    [SerializeField] private List<CycleStepOnEnter> cycle_datas = new List<CycleStepOnEnter>();
    private int current_cycle_index = 0;
    private CycleStepOnEnter current_cycle => cycle_datas[current_cycle_index];

    // DESCRIPTABLE
    public string Name => current_cycle.label;
    public string Description => current_cycle.description;

    [Header("Colorers")]
    public List<UI_Colorer> colorers = new List<UI_Colorer>();
    public List<UI_Colorer> Colorers => colorers;

    [Header("Labels")]
    private List<TextMeshProUGUI> _labels = new List<TextMeshProUGUI>();
    public List<TextMeshProUGUI> Labels
    {
        get
        {
            if (_labels.Count == 0)
            {
                foreach (UI_Colorer colorer in colorers)
                {
                    TextMeshProUGUI label = colorer.GetComponent<TextMeshProUGUI>();
                    if (label != null) { _labels.Add(label); }
                }
            }
            else
            {
                _labels.RemoveAll(label => label == null);
            }
            return _labels;
        }
    }


    [Header("Potential Setting")]
    [SerializeField] private string setting_name;
    [SerializeField] private Setting setting;

    // START
    [Header("Start Settings")]
    public int start_cycle_index = 0;
    public bool fire_event_on_start = true;

    [Header("OnEnable Settings")]
    public bool reset_on_enable = true;
    public bool fire_event_on_enable = true;
    
    // START DESTROY SETTING
    private void Start()
    {
        // we try to extract the setting from the setting name
        if (!string.IsNullOrEmpty(setting_name)) { setting = SettingsManager.Instance?.GetSetting(setting_name); }
        if (setting != null) { setting.OnValueChanged += onSettingValueChanged; onSettingValueChanged(setting.Value); return; }
        
        SwitchToCycle(start_cycle_index); // we initialize the button with the first cycle data
        if (fire_event_on_start) { current_cycle.onEnterEvent.Invoke(); }
    }
    private void OnDestroy()
    {
        if (setting != null) { setting.OnValueChanged -= onSettingValueChanged; }
    }
    private void onSettingValueChanged(float new_value)
    {
        CycleStepOnEnter cycle_data = null;
        int index = 0;

        // we check if it is a StringSetting
        if (setting is StringSetting string_setting)
        {
            // we try to find the cycle data with the value name corresponding to the new value
            cycle_data = cycle_datas.FirstOrDefault(c => c.name == string_setting.ToString());
            if (cycle_data == null) { return; }

            // we switch to the cycle data
            index = cycle_datas.IndexOf(cycle_data);
            SwitchToCycle(index);

            // and we fire the previous cycle event to update the button with the new cycle data
            int previous_cycle_index = index - 1;
            if (previous_cycle_index < 0) { previous_cycle_index = cycle_datas.Count - 1; }
            cycle_datas[previous_cycle_index].onEnterEvent.Invoke();
            return;
        }
    }

    // ON ENABLE ON DISABLE
    private void OnEnable()
    {
        if (!reset_on_enable) { return; }
        SwitchToCycle(start_cycle_index); // we initialize the button with the first cycle data
        if (fire_event_on_enable) { current_cycle.onEnterEvent.Invoke(); }
    }

    // POINTER HANDLER
    public override void OnPointerEnter(PointerEventData eventData)
    {
        base.OnPointerEnter(eventData);

        // we change the icon color
        btn_icon.color = current_cycle.iconHoverColor;
        image.color = current_cycle.baseColor; // and the main image color

        // we color all colorers
        for (int i = 0; i < colorers.Count; i++)
        {
            colorers[i].ApplyColor(current_cycle.baseColor);
        }
    }
    public override void OnPointerExit(PointerEventData eventData)
    {
        base.OnPointerExit(eventData);

        // we change the icon color
        btn_icon.color = current_cycle.baseColor;
        image.color = current_cycle.hoverColor; // and the main image color

        // we color all colorers
        for (int i = 0; i < colorers.Count; i++)
        {
            colorers[i].RevertColor();
        }
    }
    public override void OnPointerClick(PointerEventData eventData)
    {
        base.OnPointerClick(eventData);

        // we switch to the next cycle
        // if (auto_cycle_on_click) { SwitchToCycle(current_cycle_index + 1); }
        // ! WE ALWAYS CYCLE ON CLICK here !! it is
        // ! the main diff with UI_CycleButton
        // ! since the event is fired when entering a new state, if we don't cycle on click then event are never fired !
        SwitchAndFireEvent(current_cycle_index + 1);
    }

    // CHANGE CYCLE
    public void SwitchToCycle(int index, bool even_if_disabled=false)
    {
        current_cycle_index = index % cycle_datas.Count;
        if (!even_if_disabled && current_cycle.disabled) { SwitchToCycle(index+1); return; }

        // we change the icon color
        btn_icon.color = Hovered ? current_cycle.iconHoverColor : current_cycle.baseColor;
        image.color = Hovered ? current_cycle.baseColor : current_cycle.hoverColor; // and the main image color

        // we color all colorers
        for (int i = 0; i < colorers.Count; i++)
        {
            if (Hovered) { colorers[i].ApplyColor(current_cycle.baseColor); }
            else { colorers[i].RevertColor(); }
        }

        // we change the icon sprite
        btn_icon.sprite = current_cycle.iconSprite;

        // we change the labels
        for (int i = 0; i < Labels.Count; i++)
        {
            Labels[i].text = current_cycle.label;
        }

        // if we have a setting we change its value to the cycle name (only if it is a StringSetting)
        if (setting is not null && setting is StringSetting string_setting)
        {
            string_setting.SetValueWithoutNotify(current_cycle.name);
        }
    }
    public void SwitchAndFireEvent(int index, bool even_if_disabled = false)
    {
        SwitchToCycle(index,even_if_disabled);
        current_cycle.onEnterEvent.Invoke();
    }
    public void DisableCycleIndex(int index)
    {
        if (index >= cycle_datas.Count) { return; }
        cycle_datas[index].disabled = true;
    }
    public void EnableCycleIndex(int index)
    {
        if (index >= cycle_datas.Count) { return; }
        cycle_datas[index].disabled = false;
    }

    // COLORANT
    public Color HoverColor => current_cycle.hoverColor;


    public void SetColors(Color base_color, Color clicked_color)
    {
        // special case for UI_EventButton the colors are inversed (the base color is the base color of the icon when not hovered -> means its the clicked one)
        current_cycle.baseColor = clicked_color;
        current_cycle.hoverColor = base_color;

        // we change the icon color
        btn_icon.color = Hovered ? current_cycle.iconHoverColor : current_cycle.baseColor;
        image.color = Hovered ? current_cycle.baseColor : current_cycle.hoverColor; // and the main image color

        // we color all colorers
        if (!Hovered) { return; } // no need to update colorers if not hovered since colorers handle their own reset color
        for (int i = 0; i < colorers.Count; i++)
        {
            colorers[i].ApplyColor(current_cycle.baseColor);
        }
    }
}

[Serializable] public class CycleStepOnEnter
{
    public string name;
    public bool disabled = false;
    public string label;
    public string description;
    public Color baseColor = Color.red;
    public Color hoverColor = Color.white;
    public Color iconHoverColor = Color.white;
    public Sprite iconSprite;
    public UnityEvent onEnterEvent;
}