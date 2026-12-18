using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Mother class of all the Capables in the game.
/// A Capable is a gameObject that can have Capacities.
/// Each Capacity is linked to an animation.
/// So every animated element in the game is a Capable.
/// </summary>
public class Capable : MonoBehaviour, Debuggable
{
    // NEW CAPACITY SYSTEM
    [Header("Capable data")]
    public CapableData data;
    public bool Loaded { get { return data is not null; } }
    private bool _unloading = false;
    public bool Unloading => _unloading;
    private bool _ready = false;
    public bool Ready => _ready && !_unloading;
    public string ID => GetStaticID();



    // OLD AREA


    // un Capable est un gameObject qui possède des capacités
    // et donc des animations (les capacités peuvent être reliées à une animation)

    [Header("CAPABLE")]
    // the analog equivalent of the anim_player.orientation which is numerical
    [SerializeField] protected Vector2 inputs; // inputs can be at 0,0
    [SerializeField] protected Vector2 orientation = new Vector2(0, -1); // orientation can't be at 0,0 -> always normalized & remember last orientation
    public Vector2 Orientation
    {
        get { return orientation; }
        set
        {
            inputs = value;

            if (value != Vector2.zero)
            {
                orientation = value.normalized;
                AnimPlayer?.SetOrientation(orientation);
            }
        }
    }
    public void ClearInputs() { inputs = Vector2.zero; } // does the same than Orientation = Vector2.zero; but more optimized
    public string Skin => (AnimPlayer == null) ? "none" : AnimPlayer.Skin;

    [Header("Capacities")]
    [SerializeField] private List<Capacity> capacities = new List<Capacity>();
    private readonly Dictionary<string, Capacity> capacityByName = new(StringComparer.Ordinal);
    private readonly Dictionary<Type, Capacity> capacityByExactType = new();
    private readonly Dictionary<Type, Capacity> capacityByAssignableTypeCache = new();

    [Header("Effects")]
    [SerializeField] protected List<Effect> effects = new List<Effect>();
    [SerializeField] protected List<float> effects_timetolive = new List<float>();


    protected bool going_to_be_destroyed = false;

    // anim player
    private AnimPlayer _anim_player = null;
    public AnimPlayer AnimPlayer
    {
        get
        {
            if (_anim_player == null)
            {
                _anim_player = GetComponent<AnimPlayer>();
                if (_anim_player == null) { _anim_player = transform.Find("anim_player")?.GetComponent<AnimPlayer>(); }
            }
            return _anim_player;
        }
        private set { _anim_player = value; }
    }

    // feet
    private Transform _feet = null;
    public Transform Feet
    {
        get
        {
            if (_feet == null) { _feet = transform.Find("feet"); }
            return _feet;
        }
    }


    [Header("Collisions")]
    private Collider2D feet_collider = null;
    public Collider2D FeetCollider
    {
        get
        {
            if (feet_collider == null)
            {
                Transform feet_transform = transform.Find("feet");
                if (feet_transform != null) { feet_collider = feet_transform.GetComponentInChildren<Collider2D>(includeInactive: true); }
            }
            return feet_collider;
        }
    }
    public float FeetRadius => FeetCollider != null ?
                            FeetCollider is CircleCollider2D circle ? circle.radius : FeetCollider.bounds.extents.x
                            : 0f;


    // un capable peut aussi avoir un inventaire & un hover
    private Inventory _inventory = null;
    public Inventory Inventory
    {
        get
        {
            if (_inventory == null)
            {
                Transform inventory_transform = transform.Find("inventory");
                if (inventory_transform == null) { return null; }
                _inventory = inventory_transform.GetComponent<Inventory>();
            }
            return _inventory;
        }
    }
    private HoverCapacity _hover = null;
    public HoverCapacity Hover
    {
        get
        {
            if (_hover == null) { _hover = GetCapacity<HoverCapacity>(); }
            return _hover;
        }
    }



    // et des capacités electroniques
    public virtual ConnectCapacity Connector
    {
        // ? réellement logique que ça soit là ça ???
        // todo on peut pas le mettre dans Hacker/Vulnerable ou simplement utiliser Device ?
        // -> +1 pour Device
        get
        {
            // we check if we have a ConnectCapacity directly
            if (HasCapacity<ConnectCapacity>()) { return GetCapacity<ConnectCapacity>(); }

            // or a connectable item
            else if (Inventory != null)
            {
                // checks if one of our items is a device
                Device device = Inventory.GetDeviceItem();
                if (device != null) { return device.Connector; }
            }

            return null;
        }
    }


    [Header("Logs")]
    public bool log = false;
    public bool activate_all_capacities_logs_on_awake = false;
    public bool log_static_data = false;

    // START
    protected virtual void OnEnable()
    {
        // we get the anim player
        Orientation = orientation;
        
        // we register the capable in the debug manager
        try { DebugManager.Instance?.GetDebuggable<EntitiesDebug>()?.AddCapable(this); }
        catch (Exception e) { Debug.LogError(e); }
    }
    protected virtual void OnDisable()
    {
        try { DebugManager.Instance?.GetDebuggable<EntitiesDebug>()?.RemoveCapable(this); }
        catch (Exception e) { Debug.LogError(e); }
    }


    // CONTROLLER EVENTS
    public virtual void OnControlled() { }
    public virtual void OnUncontrolled() { }


    // CAPACITIES REGISTERING
    public void ClearCapacities()
    {
        this.capacities.Clear();
        this.capacityByName.Clear();
        this.capacityByExactType.Clear();
        this.capacityByAssignableTypeCache.Clear();
    }
    public void RegisterCapacity(Capacity capa)
    {
        if (capacities.Contains(capa)) { return; }

        capacities.Add(capa);
        capacityByName[capa.name] = capa;
        capacityByExactType[capa.GetType()] = capa;
        capacityByAssignableTypeCache.Clear();

        if (log) { Debug.Log($"(Capable - {this.name}) Registered capacity {capa.name}"); }
    }
    public void UnregisterCapacity(Capacity capa)
    {
        if (!capacities.Remove(capa)) { return; }

        if (capacityByName.TryGetValue(capa.name, out var byName) && ReferenceEquals(byName, capa)) { capacityByName.Remove(capa.name); }
        if (capacityByExactType.TryGetValue(capa.GetType(), out var byType) && ReferenceEquals(byType, capa)) { capacityByExactType.Remove(capa.GetType()); }
        capacityByAssignableTypeCache.Clear();

        if (log) { Debug.Log($"(Capable - {this.name}) Unregistered capacity {capa.name}"); }
    }
    public void UnregisterCapacities(List<Capacity> capas)
    {
        for (int i = 0; i < capas.Count; i++) { UnregisterCapacity(capas[i]); }
    }

    // UPDATES
    protected virtual void Update()
    {
        // we update the effects
        updateEffects();
    }
    protected virtual void updateEffects()
    {
        int effects_count = effects.Count;
        int i = 0;
        while (i < effects_count)
        {
            if (effects_timetolive[i] == -888f) // -888f is the value for infinite time to live so we don't need to update it
            { i++; continue; }

            if (effects_timetolive[i] <= 0)
            {
                effects.RemoveAt(i);
                effects_timetolive.RemoveAt(i);
                effects_count--;
            }
            else
            {
                effects_timetolive[i] -= Time.deltaTime;
                i++;
            }
        }
    }

    // SETTERS
    public void OrientTowards(Vector3 target_position)
    {
        // we set the orientation
        Orientation = target_position - transform.position;
    }
    public void Orient(string direction)
    {
        // we set the orientation
        switch (direction)
        {
            case "U": Orientation = Vector2.up; break;
            case "D": Orientation = Vector2.down; break;
            case "L": Orientation = Vector2.left; break;
            case "R": Orientation = Vector2.right; break;
            case "UL": Orientation = (Vector2.up + Vector2.left).normalized; break;
            case "UR": Orientation = (Vector2.up + Vector2.right).normalized; break;
            case "DL": Orientation = (Vector2.down + Vector2.left).normalized; break;
            case "DR": Orientation = (Vector2.down + Vector2.right).normalized; break;
            default: Debug.LogWarning("Orientation " + direction + " not recognized"); break;
        }
    }

    // CAPACITIES GETTERS
    public bool HasCapacity(string name) { return capacityByName.ContainsKey(name); }
    public bool TryGetCapacity<T>(out T capacity) where T : Capacity
    {
        var type = typeof(T);

        if (capacityByExactType.TryGetValue(type, out var exact))
        {
            capacity = (T)exact;
            return capacity.Ready;
        }

        if (capacityByAssignableTypeCache.TryGetValue(type, out var cached))
        {
            capacity = (T)cached;
            return capacity.Ready;
        }

        foreach (var entry in capacities)
        {
            if (entry is T found)
            {
                capacityByAssignableTypeCache[type] = found;
                capacity = found;
                return capacity.Ready;
            }
        }

        capacity = null;
        return false;
    }
    public T GetCapacity<T>() where T : Capacity { return TryGetCapacity<T>(out var capacity) ? capacity : null; }
    public bool HasCapacity<T>() where T : Capacity { return TryGetCapacity<T>(out _); }
    public List<Capacity> GetCapacities() => new List<Capacity>(capacities);
    public string GetCapacitiesIDsList() => string.Join(", ", capacities.Select(c=>c.ID));

    // EFFECTS

    /// <summary>
    /// Add an effect to the capable with a time to live in seconds. If the effect is already present, it won't be added again.
    /// If the time to live is -888f, the effect will be infinite.
    /// </summary>
    /// <param name="effect"></param>
    /// <param name="timetolive"></param>
    public virtual void AddEffect(Effect effect, float timetolive)
    {
        if (HasEffect(effect)) { return; }
        effects.Add(effect);
        effects_timetolive.Add(timetolive);
    }
    public virtual void RemoveEffect(Effect effect)
    {
        if (!HasEffect(effect)) { return; }

        effects_timetolive.RemoveAt(effects.IndexOf(effect));
        effects.Remove(effect);
    }
    public bool HasEffect(Effect effect)
    {
        foreach (Effect e in effects)
        {
            if (e == effect)
            {
                return true;
            }
        }
        return false;
    }


    // ITEMS MANAGEMENT
    [Obsolete("Never use again, destroying Capables MUST be routed through the CapableBank")]
    public void DestroyAllItems()
    {
        if (Inventory == null || Inventory.Count == 0) { return; }

        // we drop all items on thr ground
        List<Item> items = Inventory.Items;
        for (int i = items.Count - 1; i >= 0; i--)
        {
            Item item = items[i];
            Inventory.Remove(item);
            Destroy(item.gameObject);
        }
    }
    public void DropAllItems(DropParameters parameters = null)
    {
        if (Inventory == null || Inventory.Count == 0) { return; }
        if (Controller.KEEP_INVENTORY_ON_DEATH && Controller.Capable != null && this == Controller.Capable) { return; } // we don't drop the inventory

        // we drop all items on the ground
        List<Item> items = Inventory.Items;
        Debug.Log($"(Capable) Dropping all {items.Count} items : {string.Join(", ",items.Select(i=>i.ID))}");
        for (int i = items.Count - 1; i >= 0; i--)
        {
            // check if we are the controlled capable & if this is shoes item
            if (Controller.KEEP_SHOES_ON_DEATH && Controller.Capable != null && this == Controller.Capable && items[i] is Shoes)
            {
                // we don't drop the shoes if we are the controlled capable & if the option is enabled
                continue;
            }
            if (Controller.KEEP_WEAPON_ON_DEATH && Controller.Capable != null && this == Controller.Capable && items[i] is Weapon)
            {
                // we don't drop the shoes if we are the controlled capable & if the option is enabled
                continue;
            }

            DropEngine.Instance.Drop(this, items[i], parameters);
        }
    }
    /* public void DropItem(Item item, DropParameters parameters = null)
    {
        if (Inventory == null || !Inventory.Items.Contains(item)) { return; }
        DropEngine.Instance.Drop(this, item, parameters);
    } */


    ///
    //
    /// GETTERS & DEBUG
    //
    ///

    /// <summary>
    /// this is for getting the real room of the capable,
    /// which means either the room of it, either its Container/Upper inventory one.
    /// </summary>
    public virtual string GetRealRoom()
    {
        if (TryGetCapacity(out SitCapacity sitter) && sitter.Container != null)
        {
            return sitter.Container.GetRealRoom();
        }
        if (!RoomEngine.Instance.TryGetCapableRoom(ID, out RoomData room)) { return ""; }
        return room.id;
    }




    // DEBUG
    protected virtual void OnDestroy()
    {
        going_to_be_destroyed = true;
    }
    public string GetDebugText()
    {
        string text = "name : " + name + "\n";
        text += "type : " + GetType().Name.ToLower() + "\n";
        text += "skin : " + Skin + "\n\n";
        text += $"position :\n>>> x : {transform.position.x.ToString("F2")}\n>>> y : {transform.position.y.ToString("F2")}\n";
        text += "orientation : " + AnimPlayer.orientation + $"\n>>> x : {orientation.x.ToString("F2")}\n>>> y : {orientation.y.ToString("F2")}\n";

        text += "\ncapacities : " + capacities.Count + "\n";
        List<string> capa_names = capacities.Select(c => c.name).ToList();
        text += ">>> " + string.Join(", ", capa_names) + "\n";

        if (Inventory != null)
        {
            List<Usable> usables = Inventory.Items.Where(i => i is Usable).Cast<Usable>().ToList();
            if (usables.Count > 0)
            {
                List<string> capa_from_items_names = usables.ConvertAll(i => i.UseLabel).Distinct().ToList();
                text += "capacities from items : " + capa_from_items_names.Count + "\n";
                text += ">>> " + string.Join(", ", capa_from_items_names) + "\n";
            }
        }

        return text;
    }



    ///
    //
    /// DATA MANAGEMENT
    //
    ///



    // LOAD / UNLOAD
    public virtual void LoadData(CapableData data)
    {
        // if (CapableBank.LOG_CAPACITY_ASKING) { Debug.Log($"(Capable - LoadData) Loading capable '{data.id}' of type {data.GetType().Name}: \n\n{data.GetDetails()}"); }
        _unloading = false;
        this.data = data;
        this.name = data.id;
        this.transform.position = data.position;

        // we set the layer & tag
        gameObject.layer = data.layer;
        if (!string.IsNullOrEmpty(data.tag)) { gameObject.tag = data.tag; }

        // we set the orientation
        this.Orientation = data.orientation;

        // ! the colliders & anim data are loaded directly from CapableBank since we pool them

        // we load the inventory (and so the items)
        /* if (Inventory != null)
        {
            // _inventory.Capable = this;
            _inventory.LoadInventoryData(data.inventory);
        } */

        // we add the effects
        for (int i = 0; i < data.effects.Count; i++)
        {
            AddEffect(data.effects[i], data.effects_ttl[i]);
        }
        // if (this is Movable movable && HasEffect(Effect.BeingCarried)) { movable.DisableMovements(); }


        // we fire the data loaded event BEFORE loading capacities so they can access
        // the Capable from the CapableData
        data.OnLoaded(this);

        // we load the capacities (they can't access sibling capacities for now)
        /* if (CapableBank.LOG_CAPACITY_ASKING) { Debug.Log($"(Capable - LoadData) Calling CapacitySystem loading for capacities : {string.Join(" ", data.capacities_ids)}"); }
        this.capacities.Clear();
        this.capacityByName.Clear();
        this.capacityByExactType.Clear();
        this.capacityByAssignableTypeCache.Clear();
        CapacityEngine.Instance.LoadCapacities(data.capacities_ids, this); */

        // // todo : here we could potentially do a second pass on all capacities, because now they all are loaded
        // // ? so if a capacity needs to access/modify another one, we could NOT do it in Capacity.LoadData() since
        // // ? we could not access Capable.TryGetCapacity<>() from Capacity.LoadData()
        // // ? potentially we could do it here :D
        // TOO LATE MUAHAHAH we do it in FinalizeLoad() after all :)
    }
    public virtual List<string> CapacitiesToLoad
    {
        get
        {
            if (!Loaded) { Debug.LogError($"(Capable) {ID} Can't get Capacities to load list when capable is null or not loaded !"); }
            return data.capacities_ids;
        }
    }
    public virtual void BeReady()
    {
        _ready = true;
        FinalizeLoad();
    }
    protected virtual void FinalizeLoad() { }
    public virtual void BeforeUnload()
    {
        _unloading = true;

        // we make all our capacities before unload data
        foreach (Capacity cap in capacities) { cap.BeforeUnloadData(); }
    }
    public virtual void UnloadData()
    {
        // we save the dynamic data
        SaveInstanceData();

        // here we need to unload all the capacities that we hold
        // if (CapableBank.LOG_CAPACITY_ASKING) { Debug.Log($"(Capable - UnloadData) Calling CapacitySystem unloading for capacities : {string.Join(" ", data.capacities_ids)}"); }
        // CapacityEngine.Instance.UnloadCapacities(data.capacities_ids, this);

        // we unload the inventory (and so the items)
        // Inventory?.UnloadInventoryAsync();

        // we fire the data loaded event
        data.OnUnloaded(this);
        _ready = false;
        _unloading = false;
        this.data = null;

        // ? I think we should move the 2 next lines above this.data = null ?   +1
        feet_collider = null;
        StopAllCoroutines();
    }
    public virtual void SaveInstanceData()
    {
        if (data == null) { return; }

        // we save some general data
        this.data.position = this.transform.position;

        // we save the anim player
        AnimPlayer?.SaveDynamicPlayerData(this.data.anim_data);

        // we save the inventory (and so the items)
        // Inventory?.SaveDynamicInventoryData();

        // we save the effects
        data.effects = new List<Effect>(effects);
        data.effects_ttl = new List<float>(effects_timetolive);
    }




    // GET CURRENT STATIC DATA
    /// <summary>
    /// this method is made for saving data from a prefab THAT IS NOT LOADED.
    /// it means it should run ONLY inside the editor and it may run when 
    /// the game is not started. This means we should get the data through the hierarchy only
    /// since all the lists will be null or empty
    /// </summary>
    /// <returns>CapableData the data that describes this capable</returns>
    public static Loggable<Capable> LogGSD => SaveEngine.LazyInstance != null ? SaveEngine.LazyInstance.log_gsd_capable : null;
    public virtual ICapableData GetStaticData()
    {
        LogGSD?.LogExtended($"Getting static data for capable '{name}' of type {GetType().Name}");
        CapableData static_data = new CapableData
        {
            // set base data things
            id = GetStaticID(),
            position = this.transform.position,

            // set the layer & tag
            layer = gameObject.layer,
            tag = gameObject.tag,

            // we set the kind
            kind = GetType().Name,

            // we set the orientation
            orientation = this.orientation,

            // we set the effects
            effects = new List<Effect>(effects),
            effects_ttl = new List<float>(effects_timetolive)
        };


        // we set the anim data
        LogGSD?.LogExtended($"Getting anim player data");
        static_data.anim_data = AnimPlayer?.GetStaticAnimData();

        // we set the inventory
        LogGSD?.LogExtended($"Getting inventory data");
        static_data.inventory = Inventory?.GetStaticInventoryData();

        // we set the body data
        LogGSD?.LogExtended($"Getting feet data");
        static_data.feet_data = get_static_feet_data();

        // we set the capacities
        LogGSD?.LogExtended($"Getting capacities ids data");
        static_data.capacities_ids = get_static_capacity_ids();


        return static_data;
    }
    public string GetStaticID()
    {
        if (data == null) { return name; }
        if (string.IsNullOrEmpty(data.id)) { return name; }
        return data.id;
    }
    protected List<string> get_static_capacity_ids()
    {
        List<string> capacities_ids = new List<string>();

        // we go through all children and check if we have capacities
        for (int i = 0; i < transform.childCount; i++)
        {
            Transform child = transform.GetChild(i);
            Capacity capa = child.GetComponent<Capacity>();
            if (capa == null) { continue; }
            if (capa.data.id == "") { capa.data.id = capa.name; }
            capacities_ids.Add(capa.data.id);
        }

        return capacities_ids;
    }
    protected FeetData get_static_feet_data()
    {
        FeetData feet_data = new FeetData
        {
            box_colliders = new List<BoxData>(),
            circle_colliders = new List<CircleData>()
        };

        // we go through all colliders in the body and save their data
        List<Collider2D> colliders = new List<Collider2D>();
        if (Feet != null) { colliders.AddRange(Feet.GetComponentsInChildren<Collider2D>(includeInactive: true)); }
        else
        {
            // we gather all colliders on the main gameobject
            colliders.AddRange(GetComponents<Collider2D>());
        }
        if (colliders.Count == 0) { return null; }

        LogGSD?.LogSpecific($"[get_static_feet_data] Found {colliders.Count} colliders in feet, getting their data");
        foreach (Collider2D collider in colliders)
        {
            IColliderData collider_data = ColliderBank.GetColliderData(collider);
            if (collider_data == null)
            {
                LogGSD?.Error($"[get_static_feet_data] Could not get collider data from ColliderBank for collider in capable feet, skipping this collider");
                continue;
            }
            ColliderData data = collider_data as ColliderData;
            if (data == null)
            {
                LogGSD?.Error($"[get_static_feet_data] Could not CAST collider data to ColliderData for collider in capable feet, skipping this collider");
                continue;
            }
            LogGSD?.LogVerySpecific($"[get_static_feet_data] Collider found in feet with data {data}");
            LogGSD?.LogVerySpecific($"[get_static_feet_data] Collider data details: \n{data.GetDetails()}");

            if (collider is BoxCollider2D) { feet_data.box_colliders.Add(data as BoxData); }
            else if (collider is CircleCollider2D) { feet_data.circle_colliders.Add(data as CircleData); }
        }
        LogGSD?.LogSpecific($"[get_static_feet_data] feet data gathered successfully");
        return feet_data;
    }
    public List<Capacity> GetStaticCapacities()
    {
        return GetComponentsInChildren<Capacity>(includeInactive: true).ToList();
    }
}

[Serializable]
public enum Effect
{
    // an effect is a temporary state that can be applied to a capable
    // it can be a buff, a debuff, a status, etc.
    SemiGhost, // allow a Movable to walk through other Beings
    Ghost, // a Movable can walk through other Beings & walls & objects (everything)
    Invisible, // a Being can't be seen -> change its body collider to Ghosts layer
    Invincible, // a Being can't be hurt
    ReviveAfter5Seconds, // a Being will revive after 5 seconds if it dies
    Stunned, // a Being can't attack
    RegenLife, // a Being regenerates life
    Immobile, // a Movable can't move
    Unstoppable, // a Movable can't be stopped in its attack
    BeingCarried, // a Movable is being carried (bypass all movement updates)
    Boiling, // boiling, when the water is RILLY HOT -> deals damage to beings
    Burning, // litteraly in FIRE -> deals damage mainly, also transmit heat
    CantDie, // a Being can't die (if health reaches 0, it comes back to max health)
}