#pragma warning disable 1998

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

public class Controller : MonoBehaviour
{

    ///
    //
    /// SINGLETON & SUB SYSTEMS
    //
    ///

    public static Controller _Instance;
    public static Controller LazyInstance
    {
        get
        {
            if (_Instance == null)
            {
                _Instance = FindFirstObjectByType<Controller>();
                if (_Instance == null) { Debug.LogError($"(Controller) No instance of Controller found in the scene."); }
            }
            return _Instance;
        }
    }
    public const bool KEEP_INVENTORY_ON_DEATH = false;
    public const bool KEEP_SHOES_ON_DEATH = true;
    public const bool KEEP_WEAPON_ON_DEATH = true;

    public static PersoData _perso;
    public static Perso Perso
    {
        get
        {
            if (_perso == null) { return null; }
            return _perso.Perso;
        }
    }

    public static Capable Capable
    {
        get
        {
            if (_Instance == null) { return null; }
            return _Instance.ControlledCapable;
        }
    }

    ///
    //
    /// CLASS VARIABLES
    //
    ///

    // DATA
    public ControllerData data;

    // CAPABLE RTO STACK
    private Stack<string> stack = new Stack<string>(); // holds the capable id stack, controlled_capable is NOT in the stack
    private Capable controlled_capable;
    public Capable ControlledCapable { get { return controlled_capable; } }
    public string ID { get { return controlled_capable?.ID ?? ""; } }


    [Header("Components")]
    [SerializeField] private PersoInputsController pic;
    // [SerializeField] private UI_InputsController uic;
    [SerializeField] private HackableNavigator hackable_navigator;
    [SerializeField] private ExploitNavigator exploit_navigator;
    [SerializeField] private SeeThroughHandler see_through;
    public MouseAttackDirectionIndicator MADI;


    [Header("Events")]
    public System.Action<string> OnCapableAddedToStack; // triggered only the first time a capable is controlled (until next time it's removed from stack)
    public System.Action<string> OnCapableRemovedFromStack;
    public System.Action<Capable> OnCapableControlled; // triggered each time a capable is controlled
    public System.Action<Capable> OnCapableUncontrolled;
    
    [Header("Logs")]
    [SerializeField] private bool log;
    [SerializeField] private bool log_perso;
    [SerializeField] private bool log_callbacks;
    [SerializeField] private bool enable_controller_animplayer_logs;


    private void OnEnable()
    {
        // mets les callbacks de settings
        SettingsManager.Instance.RegisterCallback("skin", OnControllerSetSkin);
        SettingsManager.Instance.RegisterCallback("ghost", OnControllerSetGhost);
    }
    private void OnDisable()
    {
        // remove callbacks
        SettingsManager.Instance.UnregisterCallback("skin", OnControllerSetSkin);
        SettingsManager.Instance.UnregisterCallback("ghost", OnControllerSetGhost);
    }


    ///
    //
    /// MAIN CONTROL METHODS 
    //
    ///


    // STACK MANAGEMENT
    public async Task<bool> Control(string capable_id)
    {
        if (string.IsNullOrEmpty(capable_id)) { return false; }
        if (controlled_capable != null && controlled_capable.ID == capable_id)
        {
            // if we are already controlling the capable, we do nothing
            if (log) { Debug.Log($"(Controller) Already controlling capable with id {capable_id}. Doing nothing."); }
            return true;
        }
        if (stack.Contains(capable_id))
        {
            // if we are already controlling the capable, we do nothing
            if (log) { Debug.LogError($"(Controller) Cannot control capable with id {capable_id} because it is already in the stack !!"); }
            return false;
        }

        // else we can control the new capable !
        string old_controller_id = controlled_capable?.ID ?? "";

        // we add the current capable to the stack if there is one
        bool controlled_new_capable = await control(capable_id);
        if (controlled_new_capable)
        {
            if (!string.IsNullOrEmpty(old_controller_id)) { stack.Push(old_controller_id); }
            OnCapableAddedToStack?.Invoke(controlled_capable.ID); // we trigger the event for the NEW CONTROLLED CAPABLE --> the "stack" in OnAddedToStack means the stack+current controlled capable, yeah i know it is weird
        }
        return controlled_new_capable;
    }
    public async Task<bool> Uncontrol(bool control_next_in_stack = true)
    {
        // we uncontrol the current capable, then we pop the stack and control the new top of the stack if there is one
        if (controlled_capable == null) { return false; }
        OnCapableRemovedFromStack?.Invoke( controlled_capable.ID);
        uncontrol();
        if (control_next_in_stack && stack.Count > 0) { return await control(stack.Pop()); }
        return true;
    }
    public async Task<bool> Uncontrol(string capable_id)
    {
        // here we want to uncontrol the capable with the given id, SO
        // we need to uncontrol the current capable, then pop until we find the capable name
        // and then control the new top of the stack if there is one
        if (controlled_capable == null) { return false; }
        if (controlled_capable.ID == capable_id) { return await Uncontrol(); }
        if (!stack.Contains(capable_id))
        {
            // if the capable is not in the stack, we do nothing
            // if (log) { Debug.Log($"(Controller) Cannot uncontrol capable with id {capable_id} because it is not in the stack !!"); }
            return false;
        }

        // else we need to pop until we find the capable name
        await Uncontrol(control_next_in_stack : false);
        bool found_target = false;
        while (stack.Count > 0 && !found_target)
        {
            string top_id = stack.Pop();
            if (top_id == capable_id) { found_target = true; }
            OnCapableRemovedFromStack?.Invoke(top_id);
        }
        if (!found_target)
        {
            Debug.LogError($"(Controller) Unexpected error while trying to uncontrol capable with id {capable_id} !!");
            return false;
        }

        // then we control the new top of the stack if there is one
        if (stack.Count > 0) { return await control(stack.Pop()); }
        return true;
    }
    public bool UncontrolAll(bool log = false)
    {
        if (controlled_capable != null)
        {
            OnCapableRemovedFromStack?.Invoke(controlled_capable.ID);
            uncontrol();

            while (stack.Count > 0)
            {
                string top_id = stack.Pop();
                OnCapableRemovedFromStack?.Invoke(top_id);
            }
        }

        // then we move back the controller transform to the core
        if (LevelEngine.LazyInstance != null && LevelEngine.LazyInstance.transform.parent != null)
        {
            transform.parent = LevelEngine.LazyInstance.transform.parent;
            transform.localPosition = Vector3.zero;
            if (log) { Debug.Log($"(Controller) Uncontrolled all capables and moved controller transform back to LevelEngine parent."); }
        }
        else
        {
            transform.parent = null;
            transform.localPosition = Vector3.zero;
            if (log) { Debug.Log($"(Controller) Uncontrolled all capables and moved controller transform back to root."); }
        }

        if (log) { Debug.Log($"(Controller) CONTROLLER SUCCESSFULLY UNCONTROLLED ALL CAPABLES"); }

        return true;
    }

    ///
    //
    /// LOW LEVEL METHODS
    //
    ///

    // CONTROL / UNCONTROL
    private async Task<bool> control(string capable_id)
    {
        // ensure the capable is loaded
        if (!CapableBank.LazyInstance.TryGetLoadedCapable(capable_id, out Capable capable))
        {
            // capable = CapableEngine.LazyInstance.LoadCapable(capable_id);
            CapableLoadTask task = CapableEngine.Instance.LoadCapableAsync(capable_id, asap: true);
            capable = await task.AwaitCapableLoad();
            if (capable == null)
            {
                Debug.LogError($"(Controller) Could not load capable '{capable_id}' so we won't control it oopsie");
                return false;
            }
        }
        if (capable is Perso perso) { _perso = (PersoData)perso.data; if (log_perso) {Debug.Log($"(Controller) new perso controlled: {perso.ID}, Controller.Perso is now {Controller.Perso.ID}"); } }

        if (enable_controller_animplayer_logs)
        {
            capable.AnimPlayer.log = true;
        }

        // next we uncontrol the current capable if there is one
        uncontrol();

        // we control the new capable
        control_capacities(capable);


        // we move the script sur le gameobject capable
        transform.parent = capable.transform;
        transform.localPosition = Vector3.zero;

        // we control the new capable
        controlled_capable = capable;
        data.controlled_capable_id = capable.ID;
        Debug.Log("(Controller) ++++++++++++++++++++++++++++" +" NOW CONTROLING ".AddColor(Color.paleTurquoise) + controlled_capable.ID);
        controlled_capable.OnControlled();
        OnCapableControlled?.Invoke(controlled_capable);

        // met les callbacks de notif
        UI_Manager.Instance.GetPool("hud").GetComponent<UI_HUD>().Notifier.SetCallbacks(controlled_capable);

        // refresh le mouse attack direction indicator
        MADI.OnCapableControlled(controlled_capable);

        // we refresh the player chunk through ChunkEngine
        ChunkEngine.LazyInstance.RefreshPlayerChunk(capable);

        // on informe le debug manager qu'on controle un nouveau capable
        DebugManager.Instance.AddDebuggable(controlled_capable, "controller");
        return true;
    }
    private void uncontrol()
    {
        if (controlled_capable == null) { return; }
        if (controlled_capable is Perso)
        {
            if (log_perso) { Debug.Log($"(Controller) perso uncontrolled: {_perso.id}, Controller.Perso is now null"); }
            _perso = null;
        }

        if (!controlled_capable.Loaded)
        {
            // si pas loadé bah on a rien besoin de faire
            controlled_capable = null;
            return;
        }

        // enleve les callbacks de notif
        UI_Manager.Instance?.GetPool<UI_HUD>()?.Notifier.RemoveCallbacks(controlled_capable);

        // refresh le mouse attack direction indicator
        MADI.OnCapableUncontrolled(controlled_capable);

        uncontrol_capacities(controlled_capable);

        // uncontrol the capable
        OnCapableUncontrolled?.Invoke(controlled_capable);
        controlled_capable.OnUncontrolled();
        Debug.Log("(Controller) ----------------------------" + " DONE CONTROLING ".AddColor(Color.purple) + controlled_capable.ID);
        controlled_capable = null;
    }

    // LOW LEVEL CONTROL METHODS
    private void control_capacities(Capable capa)
    {
        // on refresh la cam
        CameraFollow.Instance.AddTarget(capa);

        // on ajoute le callback de changement de skin
        refresh_skin_based_parameters(capa.Skin);
        capa.AnimPlayer.OnSkinChange += refresh_skin_based_parameters;

        // on désactive le Brain si le nouveau capable est un IA
        if (capa is IA ia)
        {
            // désactive le cerveau
            ia.Brain?.gameObject.SetActive(false);

            // on remet le tag
            ia.gameObject.tag = "Controlled";
        }
        // clear les tags d'attaques si on a
        if (capa.TryGetCapacity(out AttackCapacity attack_capa)) { attack_capa.ClearTags(); }

        // on assigne les différents item pools de l'inventaire à leurs UI_ItemPool respectifs
        // attach_item_pools_to_ui(capa.Inventory, capa.ID);

        // on regarde si le capable est un device
        if (capa is Device device)
        {
            // on refresh le hackable navigator pour qu'il ait une nouvelle ConnectCapacity si jamais le capable a un device
            HackableNavigator.transform.localPosition = device.Connector.transform.localPosition;

            // on bascule en pool UI_Device
            UI_Manager.Instance.GetPool("device").GetComponent<UI_Device>().SetDevice(device);
            UI_Manager.Instance.SwitchTo("device", override_transition: true);
        }

        // check exp
        if (capa.TryGetCapacity(out ExpCapacity exp_capa) && exp_capa.edata.upgrade_points > 0)
        {
            // Debug.Log("(ExpCapacity) Player has " + exp_capa.edata.upgrade_points + $" upgrade points to spend ! (when loading {capa.ID})");
            UI_Manager.Instance.GetPool<UI_HUD>().PersoLeveledUP(exp_capa.edata.level, exp_capa.edata.upgrade_points);
        }
    }
    private void uncontrol_capacities(Capable capa)
    {
        capa.AnimPlayer.OnSkinChange -= refresh_skin_based_parameters; // on enlève le callback de changement de skin

        // clear les inputs & stoppe les déplacements
        capa.ClearInputs();
        if (capa.TryGetCapacity(out WalkCapacity walk_capa))
        {
            walk_capa.walk_percentage_target = 0f;
        }

        // reset le behaviour
        if (capa is IA old_ia)
        {
            // todo update this with MotorCapacity
            // on réactive l'ancien Brain si le capable actuel est une ia
            old_ia.Brain?.gameObject.SetActive(true);

            // on remet le tag
            old_ia.gameObject.tag = old_ia.BaseTag;
        }

        // reset les tags d'attaques si on a
        if (capa.TryGetCapacity(out AttackCapacity attack_capa)) { attack_capa.ResetTags(); }

        // on enleve le device du UI_Device
        if (capa is Device)
        {
            UI_Manager.Instance.GetPool<UI_Device>()?.ClearDevice();
            UI_Manager.Instance.UnstackPool("device", override_transition: true);
        }

        // on déconnecte la connect capacity
        if (capa.TryGetCapacity(out ConnectCapacity connect_capa)) { connect_capa.Disconnect(); }


        // reset l'inventory
        // unattach_ui_item_pools();
        if (capa.Inventory != null) { capa.Inventory.DisableLogs(); }

        // on refresh la cam
        CameraFollow.Instance.RemoveTarget(capa);
    }
    private void refresh_skin_based_parameters(string skin)
    {
        // if (log) { Debug.Log("(Controller) refreshing skin based parameters for skin " + skin + (Capable != null ? $"(on capable {Capable.ID})" : "")); }

        // on refresh le see through pour remettre la tete bien centrée
        see_through.Refresh(skin);
    }





    ///
    //
    /// PERSO CALLBACKS
    //
    ///

    public void OnControllerDied(CapableData cdata)
    {
        if (Capable == null) { return; }
        if (log_callbacks) { Debug.Log($"(Controller) '{cdata.id}' just died !! (controller.capable is '{Capable.ID}') and stack is {GetStackDetails()}"); }

        // we do the biggest screenshake
        CameraShaker.Instance.Shake(4f);

        if (stack.Count >= 1) { return; } // it is ok ! we will just control the previous one in the stack

        // else we have no entity to control, we need to call Perso.Die
        Perso.Deaths += 1; // on incrémente le nombre de morts du perso
        Debug.Log("YOU DIED");
        GameManager.State = GameState.Respawning;

        // on affiche un floating text
        FloatingDmgProvider.Instance.TextManager.addFloatingText("YOU DIED", transform.position + new Vector3(0, 0.5f, 0), "red");

        // on switch au game_over panel
        UI_Manager.Instance.SwitchTo("game_over", force: true, override_transition: true);
    }

    public void OnControllerHealed(float heal_amount)
    {
        if (heal_amount == 0f) { return; }
        if (Capable == null) { return; }
        if (log_callbacks) { Debug.Log($"(Controller) '{Capable.ID}' just healed {heal_amount} of life !!"); }

        // si on est sur le hud, on met à jour le chroma du PostProcessManager
        if (!UI_Manager.Instance.IsOnHUD()) { return; }
        PostProcessManager.Instance.UpdateChroma();
        
    }
    public void OnControllerTookDamage(float damage_took, Force knockback)
    {
        if (Capable == null) { return; }
        if (log_callbacks) { Debug.Log($"(Controller) '{Capable.ID}' just took {damage_took} of damage (aoutch)"); }

        // we make a little screenshake if perso
        float shake_magnitude = damage_took / Capable.GetCapacity<HealthCapacity>().Health;
        CameraShaker.Instance.Shake(shake_magnitude);

        // we shake the colors of the life bar
        if (!UI_Manager.Instance.IsOnHUD()) { return; }
        UI_Manager.Instance.GetPool<UI_HUD>().PersoTookDamage();
    }
    private void OnControllerSetSkin(Setting setting)
    {
        if (Perso == null) { return; }
        Perso.SetSkin(setting);
    }
    private void OnControllerSetGhost(Setting setting)
    {
        if (Perso == null) { return; }
        Perso.SetGhost(setting);
    }







    ///
    //
    /// DESPAWN / RESPAWN / SOFA METHODS
    //
    ///

    // HANDLE DESPAWN
    private string duplicated_perso_for_respawn = null;
    public async void handle_capable_despawning(CapableData data)
    {
        if (!IsCapableControlledSomewhere(data.id)) { return; }
        if (Perso.ID == data.id)
        {
            // we get the controlled capable data so we can modify few things (heal max, apply respawn point, etc)

            // first we update its inventory so its data is fresh :)
            if (log_callbacks) { Debug.Log($"(Controller) Controller Despawned. Old data of {data.id} is : {data.GetDetails()}"); }
            Perso.Inventory.SaveDynamicInventoryData();

            // ! important : we duplicate EXISTING DATA so the capable will receive new id otherwise we will have 2 capables
            // ! sharing the same id (and a controlled id which is even worse)
            CapableData new_data = CapableEngine.LazyInstance.DuplicateExistingData(data);
            if (new_data == null)
            {
                Debug.LogError($"(Controller) There were some errors while duplicating the perso data from the CapableEngine !!");
                return;
            }
            duplicated_perso_for_respawn = new_data.id;
            if (log_callbacks) { Debug.Log($"(Controller) Controller Despawned. Duplicated existing data of {data.id} inside new data of {new_data.id} : {new_data.GetDetails()}"); }
        }
        try { await Uncontrol(data.id); }
        catch (Exception e) { Debug.LogError($"(Controller) Handle capable despawned catched an exception during Uncontrol : {e.Message}"); }
    }

    // LAST SOFA REGISTRATION
    public void RegisterLastSofa(Sofa sofa)
    {
        if (string.IsNullOrEmpty(sofa.ID))
        {
            Debug.LogError("(Controller - RegisterLastSofa) Sofa parameter has a null or empty ID...");
            return;
        }
        data.last_sofa_id = sofa.ID;
    }

    // RESPAWN
    public async Task RespawnPerso()
    {
        if (Perso != null) { return; } // if we already control a perso, we do nothing

        // we duplicate the data so we have one :D
        ControllerData new_data = data.Duplicate();

        // we unload the data (this.data will == null)
        UnloadData();

        // get the capable data
        if (string.IsNullOrEmpty(duplicated_perso_for_respawn)) { Debug.LogError("(Controller) Error while respawning perso : duplicated perso for respawn is null :\n" + new_data.GetDetails()); }
        CapableData capable = CapableEngine.LazyInstance.GetCapableDataFromID(duplicated_perso_for_respawn);
        new_data.controlled_capable_id = capable.id;
        duplicated_perso_for_respawn = null;

        // apply the last sofa id
        SofaData last_sofa = (SofaData) CapableEngine.LazyInstance.GetCapableDataFromID(new_data.last_sofa_id);
        if (last_sofa == null) { capable.position = Vector3.zero; }
        else
        {
            last_sofa.contained_capable_ids.Add(capable.id);
            new_data.container_id = new_data.last_sofa_id;
        }

        // we get the capacity ids
        List<CapacityData> capacities_data = CapacityEngine.LazyInstance.GetCapacitiesDataFromIDs(capable.capacities_ids);
        foreach (CapacityData capa_data in capacities_data)
        {
            if (capa_data is HealthData health_data)
            {
                // we heal the perso to max
                health_data.health = health_data.max_health;
                break;
            }
        }

        if (log) { Debug.Log($"(Controller) Duplicated existing data for '{capable.id}' & Ready to load data :\n{capable.GetDetails()}"); }

        // then we load the controller data again, which will load the capable data we just modified
        await LoadData(new_data, tp: false);
        GameManager.State = GameState.Gaming;
    }


    ///
    //
    /// GETTERS & OTHERS
    //
    ///


    // GETTERS
    public EndlessInput<T> GetEndlessInput<T>(string name) where T : struct
    {
        EndlessInput<T> endinp = PIC.get_endless_input<T>(name);
        return endinp;
    }
    public HackableNavigator HackableNavigator { get { return hackable_navigator; } }
    public ExploitNavigator ExploitNavigator { get { return exploit_navigator; } }
    public SeeThroughHandler SeeThrough { get { return see_through; } }
    public PersoInputsController PIC { get { return pic; } }
    public bool IsCapableControlledSomewhere(string id)
    {
        if (Capable == null) { return false; } // we don't control anything, so we don't care
        if (Capable.ID == id) { return true; }
        foreach (string controlled in stack)
        {
            if (controlled == id) { return true; }
        }
        return false;
    }
    public string GetStackDetails()
    {
        string debug = "controller stack details :\n";
        if (Capable != null) { debug += " - " + controlled_capable.ID + "\n"; }
        foreach (string id in stack) { debug += " - " + id + "\n"; }
        return debug;
    }
    public string GetControllerPosition()
    {
        Capable controller = ControlledCapable;
        if (controller == null) { return "no controller"; }

        string details = $" - controller : {controller.ID}";
        details += $" - position : {controller.transform.position}";
        // details += $" - position : {controller.transform.position}";
        return details;
    }
    public static bool IsControlledCapableOrContainer(string id)
    {
        if (Capable == null) { return false; }
        if (Capable.ID == id) { return true; }

        // we have a capable but not with the specified id. we check for a container
        if (!Capable.TryGetCapacity(out SitCapacity sitter)) { return false; }
        Container container = sitter.CurrentSofa;
        if (container == null) { return false; }
        return container.ID == id;

        // ! this method has 2 flaws
        // 1. this does not check in the stack
        // 2. this only allows 1 level of containment.
        //    what is the container is inside a container ? can this happen ?
    }

    // CLEAR STACK
    public void ClearStack()
    {
        // ? should we fire events here ?
        stack.Clear();
    }
    private void OnDestroy()
    {
        Debug.LogWarning($"(Controller) OnDestroy called holy shit that's terrible, " +"fear the Controller.LazyInstance error log muahahah".AddColor(Color.paleTurquoise));
    }

    ///
    //
    /// DATA MANAGEMENT
    //
    ///

    
    public async Awaitable LoadWorldData(string world_id, bool log)
    {
        if (log) { Debug.Log($"(Controller) Loading controller data for world with id '{world_id}' ..."); }


        // get the controller data
        ControllerData data = LoadWorldControllerData(world_id);
        if (data == null) { return; }

        // load the data & control the initial capable
        await LoadData(data, tp:true);

        // register to CapableEngine despawn event
        CapableEngine.LazyInstance.OnCapableDespawning += handle_capable_despawning;

        if (log) { Debug.Log($"(Controller) CONTROLLER SUCCESSFULLY LOADED for '{world_id}' !\n{data.GetDetails()}"); }
    }
    public async Awaitable UnloadWorldData(bool log)
    {
        if (log) { Debug.Log($"(Controller) Unloading controller data ..."); }

        // unregister to CapableEngine despawn event
        CapableEngine.LazyInstance.OnCapableDespawning -= handle_capable_despawning;
        
        UncontrolAll(log);

        if (log) { Debug.Log($"(Controller) CONTROLLER SUCCESSFULLY UNLOADED !"); }
    }

    // DATA MANAGEMENT
    [Header("On Load Data parameters")]
    [Tooltip("If true, the controller will respawn the template capable EACH time the world is loaded ! THIS MEANS YOU LOSE INVENTORY & POSITION, don't enable this if you don't need it")]
    [SerializeField] private bool respawn_template = false;
    public async Task LoadData(ControllerData data, bool tp = true)
    {
        if (log) { Debug.Log($"(Controller) Controller data ready to be loaded : {data.GetDetails()}"); }
        this.data = data;
        stack.Clear();

        #if !UNITY_EDITOR
        if (respawn_template) { Debug.LogError("(Controller) Respawning template on world loading is enabled! You will always lose your inventory & position! If you don't want this, please download another subrunner version :D"); }
        #endif

        string capable_id = data.controlled_capable_id;
        if (string.IsNullOrEmpty(capable_id)) { capable_id = data.capable_template; }
        if (string.IsNullOrEmpty(capable_id))
        {
            Debug.LogError($"(Controller) No capable id defined in controller data !!");
            return;
        }
        if (respawn_template) { capable_id = data.capable_template; } // we always assign the new perso as template // ! mainly debug, never put this to true in build

        // if we have a container id we need to load it instantly because otherwise we won't be able to load
        // the controller capable which is inside the container
        if (!string.IsNullOrEmpty(data.container_id))
        {
            ContainerData container = CapableEngine.LazyInstance.GetCapableDataFromID(data.container_id) as ContainerData;
            if (container == null)
            {
                container = CapableEngine.LazyInstance.DuplicateTemplate(data.container_id) as ContainerData;
                if (container == null) { Debug.LogError($"(Controller) Could not get container data '{data.container_id}' (must be real id or template) so we probably won't be able to load controller"); }
            }

            // if the container is not loaded, we load it and that's it (it will then load the contained capable accordingly)
            if (CapableBank.LazyInstance.TryGetLoadedCapable(container.id, out Capable container_capable))
            {
                // if the container IS loaded, it means we need to first, load the capable, then make it sit on the container
                // Capable capable = CapableEngine.LazyInstance.LoadCapable(capable_id);
                CapableLoadTask task = CapableEngine.Instance.LoadCapableAsync(capable_id);
                Capable capable = await task.AwaitCapableLoad();
                capable_id = capable.ID;

                if (log) { Debug.Log($"(Controller) Making the capable {capable_id} sit on the container : {container_capable.ID}"); }


                Sofa sofa = (Sofa) container_capable;

                // then we make it sit on the container
                if (!capable.TryGetCapacity(out SitCapacity sc))
                {
                    Debug.LogError($"(Controller) Just loaded next controlled capable '{capable_id}' has no sit capacity");
                }
                else { capable.GetCapacity<SitCapacity>().Sit(sofa, instant: true); }
            }
            else
            {
                // we make sure the container contains the reference to capable id so it will load it accordingly
                if (!container.contained_capable_ids.Contains(capable_id))
                {
                    container.contained_capable_ids.Add(capable_id);
                }

                // then we load the container (since it is not loaded)
                if (log) { Debug.Log($"(Controller) Loading {capable_id}'s container which is '{container.id}' because it is not loaded. this should load the controlled capable as well"); }
                CapableLoadTask task = CapableEngine.Instance.LoadCapableAsync(container.id);
                Capable sofa = await task.AwaitCapableLoad();
                // Capable sofa = CapableEngine.LazyInstance.LoadCapable(container.id);
                if (sofa == null)
                {
                    Debug.LogError($"(Controller) Failed to load instantly the container capable : '{container.id}' :\n{container.GetDetails()}");
                    return;
                }
            }
        }



        // load the controlled capable
        if (!await Control(capable_id))
        {
            Debug.LogError($"(Controller) Failed to control controller capable : '{capable_id}'");
            return;
        }

        // here we can tp the camera to the controlled capable position
        this.data.controlled_capable_id = Capable.ID;
        CameraFollow.Instance.AddTarget(Capable, tp: tp);

        // load the capable stack
        if (data.stack_capable_ids != null)
        {
            foreach (string id in data.stack_capable_ids)
            {
                if (string.IsNullOrEmpty(id)) { continue; }
                if (controlled_capable?.ID == id) { continue; } // make sure we don't add our controlled capable
                stack.Push(id);
            }
        }

    }
    public virtual void UnloadData()
    {
        // uncontrol everything
        UncontrolAll();

        this.data = null;

        // clear the data
        ClearStack();
    }

    // STATIC METHODS
    public static ControllerData LoadWorldControllerData(string world_id)
    {
        if (string.IsNullOrEmpty(world_id)) { return null; }
        WorldSaveData save = SaveEngine.GetWorldSave(world_id);
        if (save == null) { return null; }
        return save.controller;
    }
    }