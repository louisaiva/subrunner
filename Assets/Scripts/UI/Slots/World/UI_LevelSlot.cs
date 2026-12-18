using System;
using TMPro;
using UnityEngine;

public class UI_LevelSlot : UI_EventButton, Descriptable
{
    private string world_id;
    private LevelData level_data;

    [Header("Components")]
    [SerializeField] private TextMeshProUGUI name_text;
    [SerializeField] private UI_CycleButton build_button;
    [SerializeField] private UI_CycleButton save_button;
    [SerializeField] private UI_SlotAnimator build_animator;
    [SerializeField] private UI_SlotAnimator save_animator;

    // INITIALIZATION & DESTRUCTION
    public void Initialize(string world_id, LevelData lvl_data)
    {
        this.world_id = world_id;
        this.level_data = lvl_data;

        // we set the level name
        if (lvl_data != null) { name_text.text = lvl_data.id; }
    }
    protected override void Start()
    {
        base.Start();
        OnAppeared();
    }

    // CLICK HANDLER
    public void EditLevel()
    {
        WorldBuilder.EditLevel(level_data.id);
        UI_Manager.Instance.StackPool("dev_level_builder");
    }
    public void BuildLevel() => WorldBuilder.BuildLevel(level_data.id);
    public void SaveLevel() => WorldBuilder.SaveLevel(level_data.id);

    // DESCRIPTABLE
    public string ID => level_data?.id;
    public string Name => level_data != null ? level_data.id : "/!\\ no level data /!\\";
    public string Description => get_description();
    private string get_description()
    {
        if (level_data == null) { return "No level data."; }

        string description = $"<b>Rooms</b> : ";
        if (level_data.rooms_ids == null || level_data.rooms_ids.Count == 0)
        {
            description += "no rooms :\\\\\\";
            return description;
        }
        description += $"{level_data.rooms_ids.Count} \n\n";
        foreach (string id in level_data.rooms_ids)
        {
            description += $"{id}  -\n";
        }
        return description;
    }


    // BUTTONS LOGIC
    internal void OnAppeared()
    {
        build_button.SwitchToCycle(0);
        build_button.Enable();
        save_button.SwitchToCycle(0);
        save_button.Disable();
    }
    internal void OnLevelBuilding()
    {
        build_button.Disable();
        save_button.Disable();

        // we set the build button to working
        build_animator.enabled = true;
        build_animator.Play("building");
    }
    internal void OnLevelBuiltAndTranslated()
    {
        build_animator.enabled = false;
        build_button.SwitchToCycle(1);
        // build_button.Enable(); // todo : change this when we make an option to check inside the built level
        build_button.Disable(); // todo : change this when we make an option to check inside the built level
        save_button.Enable();
    }
    internal void OnLevelSaving()
    {
        build_button.Disable();
        save_button.Disable();

        // we set the save button to working
        save_animator.enabled = true;
        save_animator.Play("building");
    }
    internal void OnLevelSaved()
    {
        save_animator.enabled = false;
        build_button.Disable();
        save_button.SwitchToCycle(1);
        save_button.Disable();
    }
}