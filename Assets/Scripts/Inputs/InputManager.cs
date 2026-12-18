using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using System;
using System.Collections;
using Unity.VisualScripting;
using System.Collections.Generic;
using System.Linq;

public class InputManager : MonoBehaviour
{



    /// SUBSYSTEMS
    private IF_Bank _if_bank;
    public IF_Bank IF_Bank
    {
        get
        {
            if (_if_bank != null) { return _if_bank; }
            _if_bank = GetComponentInChildren<IF_Bank>(includeInactive:true);
            return _if_bank;
        }
    }




    [Header("INPUT MANAGER")]
    [SerializeField] private string current_input_type = "keyboard"; // keyboard or gamepad
    public string CurrentInputType => current_input_type;
    public bool UsingGamepad { get; private set; } = false;
    public event Action<string> OnInputTypeChanged = delegate { };
    public PlayerInputActions inputs;
    private InputSystemUIInputModule ui_input_module;


    [Header("Inputs thresholds")]
    [SerializeField] public float JOYSTICK_MIN_THRESHOLD = 0.3f;
    [SerializeField] public float JOYSTICK_MAX_THRESHOLD = 0.95f;
    [SerializeField] public float BUTTON_MIN_THRESHOLD = 0.2f;
    [SerializeField] public float BUTTON_MAX_THRESHOLD = 0.8f;
    [SerializeField] public float MOUSE_DELTA_MIN_THRESHOLD = 5f;
    public float MOUSE_DELTA_BIG_THRESHOLD = 15f;

    [Header("Inputing endlessly")]
    [SerializeField] public float BUTTON_ENDLESSLY_SHORT_THRESHOLD = 0.3f; // time threshold input need to be maintain before inputing endlessly
    [SerializeField] public float BUTTON_ENDLESSLY_SHORT_DELAY = 0.06f; // when inputing endlessly, delay btwn each input
    [SerializeField] public float BUTTON_ENDLESSLY_LONG_THRESHOLD = 0.6f; // time threshold input need to be maintain before inputing endlessly
    [SerializeField] public float BUTTON_ENDLESSLY_LONG_DELAY = 0.1f; // when inputing endlessly, delay btwn each input
    [SerializeField] public float BUTTON_ENDLESSLY_XTREM_LONG_THRESHOLD = 2f;
    [SerializeField] public float BUTTON_ENDLESSLY_XTREM_LONG_DELAY = 0.4f;

    // private bool callbacks_sets = false;

    [Header("Logs")]
    public bool log = false;
    public bool log_input_maps_enabled = false;
    public bool log_get_bindings = false;
    public bool log_get_action = false;


    // AWAKE & SINGLETON LOGIC
    public static InputManager Instance { get; private set; }
    public static InputManager LazyInstance
    {
        get
        {
            if (Instance != null) { return Instance; }
            Instance = FindFirstObjectByType<InputManager>(FindObjectsInactive.Include);
            return Instance;
        }
    }
    private void Awake()
    {
        if (Instance == null) { Instance = this; }
        else if (Instance != this) { Destroy(gameObject); return; }

        // on récupère le module d'input system ui
        ui_input_module = GetComponent<InputSystemUIInputModule>();
        if (ui_input_module != null) { ui_input_module.enabled = false; }
        else { Debug.LogWarning("(InputManager) no InputSystemUIInputModule found on " + gameObject.name); }

        // on crée les inputs
        inputs = new PlayerInputActions();
        IF_Bank.GenerateDynamicKeyboardBindings(inputs.feedbacks);

        // on active les inputs
        inputs.perso.Enable();
        inputs.UI.Enable();
        inputs.any.Enable();
        inputs.menus.Enable();
        inputs.feedbacks.Enable();
        inputs.settings.Enable();
        inputs.camera.Enable();

        

        Invoke(nameof(set_callbacks), 0.2f); // slight delay to avoid issues on start
    }
    private void set_callbacks()
    {

        // on ajoute les listeners
        inputs.any.keyboard.performed += ctx => setInputType("keyboard");
        inputs.any.gamepad.performed += ctx => setInputType("gamepad");
        Cursor.visible = current_input_type == "keyboard"; // set the cursor for the first time so we hide it if needed
        if (log) { Debug.Log("(InputManager) input type callbacks set"); }
        
        // et certains listeners d'actions spécifiques
        inputs.settings.F1.performed += ctx => SettingsManager.Instance.Toggle("dev_minimap");
        // inputs.settings.F2.performed += ctx => SettingsManager.Instance.Toggle();
        inputs.settings.F3.performed += ctx => handle_f3();
        inputs.settings.F5.performed += ctx => WorldPlacer.LazyInstance?.AskAndThenStartPlacingObject();
        inputs.settings.F8.performed += ctx => handle_f8();
        inputs.settings.F11.performed += ctx => SettingsManager.Instance.Toggle("fullscreen");
    }
    private void handle_f3()
    {
        StepSetting debug_setting = SettingsManager.Instance.GetSetting("debug") as StepSetting;
        // Debug.Log("(InputManager) F3 pressed, debug setting: " + debug_setting);
        debug_setting.ScrollLooping();
    }
    private void handle_f8()
    {
        if (GameManager.State != GameState.Gaming
         && GameManager.State != GameState.Paused
         && GameManager.State != GameState.Building
        ) { return; }
        if (UI_Manager.Instance.IsStacked("dev_terminal")) { UI_Manager.Instance.UnstackPool("dev_terminal"); }
        else { UI_Manager.Instance.StackPool("dev_terminal"); }
    }

    void Update()
    {
        if (log_input_maps_enabled)
        {
            string s = "inputs maps: \n\t";
            s += "- perso : " + inputs.perso.enabled + "\n\t";
            s += "- ui : " + inputs.UI.enabled + "\n\t";
            s += "- any : " + inputs.any.enabled + "\n\t";
            // s += "- enhanced_perso : " + inputs.enhanced_perso.enabled + "\n\t";
            s += "- menus : " + inputs.menus.enabled + "\n\t";
            Debug.Log(s);
        }
    }

    // SWITCH INPUTS TYPE
    private void setInputType(string input_type)
    {
        if (current_input_type == input_type) { return; }

        // on met à jour le type d'input
        current_input_type = input_type;
        UsingGamepad = input_type == "gamepad";
        // input_system_ui_input_module.enabled = input_type == "keyboard";
        Cursor.visible = input_type == "keyboard";
        if (log) { Debug.Log("(InputManager) switching to " + input_type); }
        OnInputTypeChanged?.Invoke(current_input_type);
    }


    // getters
    public InputAction GetAction(InputActionReference reference)
    {
        if (reference == null)
        {
            if (log_get_action) { Debug.LogWarning("(InputManager) GetAction called with null reference"); }
            return null;
        }

        // on récupère le nom de l'action
        string action_name = reference.ToString();

        // on découpe le nom de l'action avec : 
        string[] action_name_parts = action_name.Split(':');
        if (action_name_parts.Length > 1) { action_name = action_name_parts[1]; }

        // on retourne l'action
        return getActionFromString(action_name);
    }
    private InputAction getActionFromString(string action_name)
    {
        // on découpe via / pour avoir l'inputMap
        string[] action_name_parts = action_name.Split('/');
        if (action_name_parts.Length < 2) { return null; }
        string inputMap = action_name_parts[0];
        action_name = action_name_parts[1];

        // on instancie l'action
        InputAction action = null;

        // on récupère l'action
        if (inputMap == "perso") { action = inputs.perso.Get()[action_name]; }
        else if (inputMap == "UI") { action = inputs.UI.Get()[action_name]; }
        else if (inputMap == "any") { action = inputs.any.Get()[action_name]; }
        else if (inputMap == "menus") { action = inputs.menus.Get()[action_name]; }
        else if (inputMap == "feedbacks") { action = inputs.feedbacks.Get()[action_name]; }
        // else if (inputMap == "enhanced_perso") { action = inputs.enhanced_perso.Get()[action_name]; }

        // on log
        if (log_get_action) { Debug.Log("(InputManager) getting action : " + action_name + " from " + inputMap + " returned " + action); }

        // on retourne l'action
        return action;
    }
    public void GetActionBindingForAction(string action_name, ref string kb_key, ref string gm_key)
    {
        InputAction input = getActionFromString(action_name);
        if (input == null) { return; }

        var bindings = input.bindings;
        if (log_get_bindings) { Debug.Log($"(InputManager) Action '{action_name}' found {bindings.Count} bindings :"); }
        foreach (InputBinding binding in bindings)
        {
            string[] schems = binding.groups.Split(";");
            string first_part = binding.path.Split("/").FirstOrDefault() + "/";
            string reference = binding.path.Replace(first_part, "");
            if (log_get_bindings) { Debug.Log($"(InputManager) Biding is {reference} on schem(s) {string.Join(" & ", schems)} : {binding}"); }
            if (schems.Contains("keyboard")) { kb_key = reference; }
            else if (schems.Contains("xbox")) { gm_key = reference; }
        }
    }
    public Vector2 PersoMovementInputs
    {
        get
        {
            if (UsingGamepad) { return inputs.perso.move.ReadValue<Vector2>(); } // already normalized
            else { return inputs.perso.move.ReadValue<Vector2>().normalized; } // keyboard inputs need to be normalized to avoid diagonal advantage
        }
    }
    public Vector2 CameraMovementInputs
    {
        get
        {
            if (UsingGamepad) { return inputs.camera.move.ReadValue<Vector2>(); } // already normalized
            else { return inputs.camera.move.ReadValue<Vector2>().normalized; } // keyboard inputs need to be normalized to avoid diagonal advantage
        }
    }



    // ITEM POOL <-> BINDING
    [Header("Binding of Item Pools")]
    [SerializeField] private List<ItemPoolBinding> pool_bindings;
    public string GetActionFromItemPool(ItemPool pool)
    {
        foreach (ItemPoolBinding ipb in pool_bindings)
        {
            if (ipb.pool_id != pool.PoolID) { continue; }
            return ipb.action.name;
        }
        Debug.LogError("(InputManager) Could not find action name for pool : '" + pool.PoolID + "'");
        return null;
    }




    // INPUTS MAP TOGGLING
    public event Action<bool> OnPersoInputsToggled = delegate { };
    public void EnablePersoInputs()
    {
        if (log) { Debug.Log("(InputManager) enabling perso inputs"); }
        inputs.perso.Enable();

        OnPersoInputsToggled?.Invoke(true);
    }
    public void DisablePersoInputs()
    {
        if (log) { Debug.Log("(InputManager) disabling perso inputs"); }
        inputs.perso.Disable();

        OnPersoInputsToggled?.Invoke(false);
    }
    public void EnableMenuInputs()
    {
        inputs.settings.F1.Enable();
        inputs.settings.F3.Enable();
        inputs.settings.F5.Enable();
        inputs.settings.F8.Enable();
        inputs.menus.Enable();
    }
    public void DisableMenuInputs()
    {
        inputs.settings.F1.Disable();
        inputs.settings.F3.Disable();
        inputs.settings.F5.Disable();
        inputs.settings.F8.Disable();
        inputs.menus.Disable();
    }


    // INPUT MODULE TOGGLING
    public void EnableInputModule()
    {
        if (log) { Debug.Log("(InputManager) enabling input module"); }
        inputs.UI.Disable();
        inputs.UI.navigate.Enable();
        inputs.UI.activate.Enable();
        inputs.UI.mouse_navigation.Enable();
        // inputs.UI.mouse_delta.Enable();
        inputs.menus.Disable();
        // ui_input_module.enabled = true;
    }
    public void DisableInputModule()
    {
        if (log) { Debug.Log("(InputManager) disabling input module"); }
        // ui_input_module.enabled = false;
        inputs.UI.Enable();
        inputs.menus.Enable();
    }

    // INPUTS COROUTINES
    public Coroutine StartInputCoroutine(IEnumerator coroutine)
    {
        return StartCoroutine(coroutine);
    }
    public void StopInputCoroutine(Coroutine coroutine)
    {
        StopCoroutine(coroutine);
    }

    // ON DESTROY
    private void OnDestroy()
    {
        OnInputTypeChanged = null;
    }

}

[Serializable] public class ItemPoolBinding
{
    public string pool_id;
    public InputActionReference action;
}