using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

#if UNITY_EDITOR
using UnityEditor;
#endif

public class CapableBank : MonoBehaviour
{

    // AWAKE & SINGLETON LOGIC
    public static CapableBank Instance { get; private set; }
    public static CapableBank LazyInstance
    {
        get
        {
            if (Instance != null) { return Instance; }
            Instance = FindFirstObjectByType<CapableBank>();
            if (Instance == null) { Debug.LogError($"No instance of CapableBank found in the scene."); }
            return Instance;
        }
    }
    public void Awake()
    {
        // singleton logic
        if (Instance == null) { Instance = this; }
        else { Destroy(gameObject); return; }

        // initialize the pools of capables & anim layers
        pooled_capables = new Dictionary<string,Stack<Capable>>();
    }


    // CAPABLE LOADING
    [Header("Loaded capables")]
    protected Dictionary<string,Capable> loaded_capables = new Dictionary<string, Capable>();
    
    [Header("Prefabs")]
    [SerializeField] protected GameObject capable_prefab; // with no kind at all : when instantiating we need to add component to it
    [SerializeField] protected GameObject feet_prefab;
    [SerializeField] protected GameObject item_pool_prefab;

    [Header("Sleeping capables")]
    [SerializeField] private bool reparent_transform = false;
    [SerializeField] protected Transform sleeping_capable_parent;
    protected Dictionary<string,Stack<Capable>> pooled_capables;
    protected HashSet<Capable> capables_in_bank = new HashSet<Capable>(); // stores all capables from instantiation (loaded & pooled ones)


    // SUB SYSTEMS
    private AnimLayerBank _anim_layer_bank;
    public AnimLayerBank LayerBank
    {
        get
        {
            if (_anim_layer_bank == null) { _anim_layer_bank = GetComponentInChildren<AnimLayerBank>(includeInactive: true); }
            return _anim_layer_bank;
        }
    }

    private MaterialBank _material_bank;
    public MaterialBank MaterialBank
    {
        get
        {
            if (_material_bank == null)
            {
                _material_bank = GetComponentInChildren<MaterialBank>(includeInactive: true);
                if (_material_bank == null) { Debug.LogError("CapableEngine: MaterialBank component not found in children."); }
            }
            return _material_bank;
        }
    }



    [Header("Logs")]
    public bool log_loading = false;
    public bool log_asking_subtasks = false;
    public static bool LOG_CAPACITY_ASKING => Instance.log_asking_subtasks;
    public bool log_inventory_build = false;
    public bool log_feet = false;
    public bool log_finalizing = false;
    public bool hide_already_did = false;

    // ACTIONS
    public Action<CapableData> OnCapableLoading = delegate { }; // fired BEFORE the data is loaded
    public Action<Capable> OnCapableLoaded = delegate { }; // fired AFTER the data is loaded
    public Action<Capable> OnCapableUnloading = delegate { }; // fired BEFORE the capable is unloaded
    public Action<CapableData> OnCapableUnloaded = delegate { }; // fired AFTER the data is unloaded


    // LOAD / UNLOAD
    public Capable Load(CapableData data, ref List<Loader.LoadTask> sub_tasks)
    {
        // first we ensure we don't have a capable like this one already
        if (loaded_capables.ContainsKey(data.id))
        {
            if (!hide_already_did) { Debug.LogError("(CapableBank) We already have a loaded capable with id : " + data.id + ". This could mean that the CapableLoader and the bank have dict integrity differences. If this capable was loaded immediately, then you should suppose big breaking issue --> the Loader will think this was just unpooled but it was not pooled, so we may end up with 2 consecutive load finalizing. wtf will happen next ??".Red()); }
            return null; // ? should we return null instead ? (it was returning null before.)
        }

        // we first try to extract a capable of the right kind from the pool
        Capable capable = extractFromPool(data.kind);
        if (capable == null) { capable = instantiate_capable(data); }

        // set the good parent for the capable based on its kind
        capable.transform.SetParent(get_parent_based_on_kind(data.kind));

        // load anim data
        LayerBank.LoadAnimData(capable.AnimPlayer, data.anim_data);

        // load items


        // and its feet
        bool force_is_trigger = data is ItemData idata && idata.is_grabbed;
        load_feet_data(capable, data.feet_data, force_is_trigger);

        // fire the callback
        OnCapableLoading?.Invoke(data);

        // we ask their items to be loaded
        if (data.inventory != null && data.inventory.PoolsCount > 0)
        {
            if (log_asking_subtasks) { Debug.Log($"(CapableBank) Loading {data.id} - Calling CapableEngine loading for items : {string.Join(",", data.inventory.GetAllItemsIds())}"); }
            sub_tasks.AddRange(capable.Inventory.LoadInventoryAsync(data.inventory, data.id));
        }

        // and if this is a container we also load their sub capables
        if (data is ContainerData cdata && cdata.contained_capable_ids.Count > 0)
        {
            if (log_asking_subtasks) { Debug.Log($"(CapableBank) Loading container {data.id} - Calling CapableEngine loading for contained capables : {string.Join(",", cdata.contained_capable_ids)}"); }
            sub_tasks.AddRange(CapableEngine.Instance.LoadCapablesAsync(cdata.contained_capable_ids));
        }

        // then we can load the data
        capable.LoadData(data);
        capable.gameObject.SetActive(true);
        loaded_capables.Add(data.id,capable);
        if (log_loading) { Debug.Log("(CapableBank) Added capable to loaded : " + data.id); }
        OnCapableLoaded?.Invoke(capable);

        // here we call CapacityEngine.LoadCapacities() to get the subtasks
        List<string> capas_to_load = capable.CapacitiesToLoad;
        if (CapacityEngine.Instance != null && capas_to_load.Count > 0)
        {
            if (log_asking_subtasks) { Debug.Log($"(CapableBank) Loading {data.id} - Calling CapacityEngine loading for capacities : {string.Join(" ", capas_to_load)}"); }
            sub_tasks.AddRange(CapacityEngine.Instance.LoadCapacitiesAsync(capas_to_load));
        }

        return capable;
    }
    public bool FinalizeCapableLoad(string id)
    {
        if (!TryGetLoadedCapable(id, out Capable capable))
        {
            Debug.LogError("(CapableBank) Could not finalize loading for '" + id + "' because bank has no corresponding loaded capable !");
            return false;
        }
        if (!capable.Loaded)
        {
            Debug.LogError("(CapableBank) Could not finalize loading for '" + id + "' because capable has null data ://" + capable);
            return false;
        }

        // we register the capacities
        capable.ClearCapacities();
        List<Capacity> capacities = CapacityBank.Instance.GetLoadedCapacities(capable.CapacitiesToLoad);

        foreach (Capacity capa in capacities)
        {
            capable.RegisterCapacity(capa);

            // we set the parent & local pos
            capa.transform.SetParent(capable.transform);
            capa.transform.localPosition = capa.data.local_position;

            // and finalize capacities as well
            capa.BeReady();
        }
        capable.BeReady();
        if (log_finalizing) { Debug.Log($"(CapableBank) Finalized loading of {capable.ID} !! Now ur free to live your life little capable"); }
        return true;
    }
    public Capable Unload(CapableData data, ref List<Loader.LoadTask> sub_tasks)
    {
        // first we ensure we don't have a capable like this one already
        if (!loaded_capables.ContainsKey(data.id))
        {
            if (!hide_already_did) { Debug.LogError("(CapableBank) We tried unloading but we have no loaded capable with id : " + data.id + ". This could mean that the CapableLoader and the bank have dict integrity differences.".Red()); }
            return null;
        }

        // get capable
        Capable capable = GetLoadedCapable(data);
        if (capable == null)
        {
            if (loaded_capables.ContainsKey(data.id))
            {
                // ! THIS LOG IS VERY IMPORTANT ! This is the way we can detect if some capables are destroyed not properly, aka if we have a leaking bank.
                // ! all capable destroyings should only happen in the bank since this is our pooler.
                // ! if a capable gets destroyed without the bank knowing, the loaded_capables dict will still carry its id as key but with a null ref as value.
                Debug.LogError($"(CapableBank) unloading {data.id} returned null but we still have a loaded capable. " + "CapableBank is LEAKING".Red() + $". Please analyze where a capable could be destroyed from outside the bank ?\n\n {(loaded_capables[data.id] == null ? "null" : loaded_capables[data.id])}");
                loaded_capables.Remove(data.id);
            }
            return null;
        }

        // fire the callback
        OnCapableUnloading?.Invoke(capable);
        capable.BeforeUnload();
        if (log_loading) { Debug.Log("(CapableBank) Unloading capable with id : " + data.id); }

        // here we call CapacityEngine.LoadCapacities() to get the subtasks
        List<string> capas_to_unload = capable.CapacitiesToLoad; // lol it says to load but it is the same shit when unloading :D
        if (capas_to_unload.Count > 0)
        {
            if (log_asking_subtasks) { Debug.Log($"(CapableBank) Unloading {data.id} - Calling CapacityEngine to unregister capacities from capable : {string.Join(" ", capas_to_unload)}"); }
            CapacityEngine.Instance.UnregisterCapacities(capas_to_unload, capable);

            if (log_asking_subtasks) { Debug.Log($"(CapableBank) Unloading {data.id} - Calling CapacityEngine unloading for capacities : {string.Join(" ", capas_to_unload)}"); }
            sub_tasks.AddRange(CapacityEngine.Instance.UnloadCapacitiesAsync(capas_to_unload));
        }

        // unload the inventory
        if (capable.Inventory != null)
        {
            if (log_asking_subtasks) { Debug.Log($"(CapableBank) Unloading {data.id} - Calling CapableEngine unloading for items : {string.Join(",", capable.Inventory.GetAllItems().Select(i=>i.ID))}"); }
            sub_tasks.AddRange(capable.Inventory.UnloadInventoryAsync());
        }

        // and if this is a container we also unload their sub capables
        if (data is ContainerData cdata && cdata.contained_capable_ids.Count > 0)
        {
            if (log_asking_subtasks) { Debug.Log($"(CapableBank) Unloading container {data.id} - Calling CapableEngine unloading for contained capables : {string.Join(",", cdata.contained_capable_ids)}"); }
            sub_tasks.AddRange(CapableEngine.Instance.UnloadCapablesAsync(cdata.contained_capable_ids));
        }

        return capable;
    }
    public Capable FinalizeCapableUnload(string id)
    {
        if (!TryGetLoadedCapable(id, out Capable capable))
        {
            if (!hide_already_did) { Debug.LogError("(CapableBank) Could not finalize unloading for '" + id + "' because bank has no corresponding loaded capable !"); }
            return null;
        }
        if (!capable.Loaded)
        {
            Debug.LogError("(CapableBank) Could not finalize unloading for '" + id + "' because capable has null data ://" + capable);
            return null;
        }
        CapableData data = capable.data;

        // unload anim data
        LayerBank.UnloadAnimData(capable.AnimPlayer);

        // unload feet colliders
        Transform feet = capable.Feet;
        Collider2D[] colliders = feet.GetComponentsInChildren<Collider2D>(includeInactive: true);
        for (int i = 0; i < colliders.Length; i++)
        {
            ColliderBank.Instance.UnloadCollider(colliders[i].gameObject);
        }

        // unload the capable's data and put it back in the pool
        string kind = capable.data.kind;
        capable.UnloadData();
        insertInPool(capable, kind);

        // remove the capable from the loaded capables list
        loaded_capables.Remove(id);
        if (log_loading) { Debug.Log("(CapableBank) Removed capable from loaded : " + id); }

        // disable the gameObject
        capable.gameObject.SetActive(false);

        // fire the callback
        OnCapableUnloaded?.Invoke(data);
        return capable;
    }




    // low level instanciating / loading
    private Capable instantiate_capable(CapableData data)
    {
        // if we have no pooled capable we need to instantiate one
        GameObject go = Instantiate(capable_prefab);
        DebugManager.Instance?.GetDebuggable<PoolersDebug>()?.OnCapableInstantiated();

        // we need to add the kind of the capable to the object
        // if (log_types) { Debug.Log($"(CapableBank) Instantiated prefab, now adding component : {data.kind}"); }
        Type kind = Type.GetType(data.kind);
        if (kind == null)
        {
            Debug.LogError($"(CapableBank) Type not found for kind: {data.kind}");
            return null;
        }

        // then we add some few things we need, related to the capable kind
        Capable capable = add_components_based_on_kind(go, kind);

        // we add the capable to the bank hashset
        capables_in_bank.Add(capable);

        // and its inventory
        build_inventory_item_pools(capable.Inventory, data.inventory);
        
        return capable;
    }
    private Capable add_components_based_on_kind(GameObject go, Type kind)
    {
        // movable
        // ! TODO this is temporary because Movable & Being will become MoveCapacity & HealthCapacity
        if (GameManager.IsKind(kind, typeof(Movable)))
        {
            Rigidbody2D rb = go.gameObject.AddComponent<Rigidbody2D>();
            rb.gravityScale = 0;
            rb.freezeRotation = true;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        }

        // we add the component corresponding to the capable kind
        Capable capable = go.gameObject.AddComponent(kind) as Capable;


        return capable;
    }
    private Transform get_parent_based_on_kind(string kind)
    {
        if (GameManager.IsKind(kind, "Item")) { return World.Instance.ItemsParent; }
        else if (GameManager.IsKind(kind, "Movable")) { return World.Instance.MovablesParent; }
        else { return World.Instance.CapablesParent; }
    }
    private void build_inventory_item_pools(Inventory inv, InventoryData data)
    {
        // we check if we have no inv or no data, no need to pull up those item pools
        if (log_inventory_build) { Debug.Log($"(CapableBank - build_inventory_item_pools) building item pools for {(inv == null ? "(inventory is null)" : inv.Capable.ID)} with {(data == null ? "(data is null)" : data.item_pools_data.Count + " items pools")}"); }
        if (inv == null) { return; }
        if (data == null || data.item_pools_data.Count == 0) { return; }
        if (data.item_pools_data.Count == 1)
        {
            if (log_inventory_build) { Debug.Log($"(CapableBank - build_inventory_item_pools) only one item pool, adding one ItemPool component to the inventory gameobject"); }
            inv.gameObject.AddComponent<ItemPool>();
            return;
        }

        // if we have more than 1 item pool, we build multiple children gameObjects otherwise
        // it will have weird issues when calling Capable.GetStaticData()

        // we get the number of pools we need to add
        for (int i = 0; i < data.item_pools_data.Count; i++)
        {
            GameObject go = Instantiate(item_pool_prefab, inv.transform);
            go.name = data.item_pools_data[i].pool_id;
            if (log_inventory_build) { Debug.Log($"(CapableBank - build_inventory_item_pools) built item pool '{go.name}' (n°{i}) for inventory {inv.Capable.ID}"); }
        }
    }

    // ANIM PLAYER & COLLIDERS
    private void load_feet_data(Capable capable, FeetData feet_data, bool force_is_trigger = false)
    {
        // checks if body data is null it means we have no colliders, we do nothing then
        if (feet_data == null) { return; }
        Transform feet = capable.Feet;

        // load box colliders
        for (int i = 0; i < feet_data.box_colliders.Count; i++)
        {
            // if (force_is_trigger) { feet_data.box_colliders[i].is_trigger = true; }
            ColliderBank.Instance.LoadCollider(feet_data.box_colliders[i], feet);
        }

        // load circle colliders
        for (int i = 0; i < feet_data.circle_colliders.Count; i++)
        {
            // if (force_is_trigger) { feet_data.circle_colliders[i].is_trigger = true; }
            ColliderBank.Instance.LoadCollider(feet_data.circle_colliders[i], feet);
        }

        if (log_feet) { Debug.Log($"(CapableBank) Loaded feet data for capable {capable.ID}, box colliders count : {feet_data.box_colliders.Count}, circle colliders count : {feet_data.circle_colliders.Count}"); }
    }

    // low level pool management
    private Capable extractFromPool(string kind)
    {
        // we look for the capable with the given kind in the pool of pooled capables
        if (pooled_capables.ContainsKey(kind) && pooled_capables[kind] is Stack<Capable> stack && stack.Count > 0)
        {
            DebugManager.Instance?.GetDebuggable<PoolersDebug>()?.OnCapableUnslept();
            return stack.Pop();
        }
        return null;
    }
    private void insertInPool(Capable capable, string kind)
    {
        // reparent if needed
        if (reparent_transform) { capable.transform.SetParent(sleeping_capable_parent); }
        
        if (!pooled_capables.ContainsKey(kind))
        {
            pooled_capables[kind] = new Stack<Capable>();
        }
        if (pooled_capables[kind] is Stack<Capable> stack)
        {
            stack.Push(capable);
            DebugManager.Instance?.GetDebuggable<PoolersDebug>()?.OnCapableSlept();
        }
    }


    // DESTROY CAPABLES
    public void DestroyAllCapablesInstantly(bool log)
    {
        destroy_all_loaded_capables(log);
        destroy_all_pooled_capables(log);
        capables_in_bank.Clear();
        if (log) { Debug.Log($"(CapableBank) All capables were successfully destroyed"); }
    }
    private void destroy_all_loaded_capables(bool log)
    {
        int destroyed_loaded_capables = 0;
        foreach (KeyValuePair<string,Capable> kvp in loaded_capables)
        {
            if (kvp.Value == null) { continue; }
            Destroy(kvp.Value.gameObject);
            destroyed_loaded_capables++;
            DebugManager.Instance?.GetDebuggable<PoolersDebug>()?.OnUnsleepyCapableDestroyed();
        }
        if (log) { Debug.Log($"(CapableBank) Clearing LOADED capables. (Destroyed gameObjects / Total cleared) : {destroyed_loaded_capables} / {loaded_capables.Count}"); }
        loaded_capables.Clear();
        if (log) { Debug.Log($"(CapableBank) All loaded capables are now destroyed and loaded_capables is cleared"); }
    }
    private void destroy_all_pooled_capables(bool log)
    {
        if (log) { Debug.Log($"(CapableBank) Destroying all POOLED capables"); }
        // we clear the pool of pooled capables to be sure to destroy all capable gameobjects in the bank
        foreach (KeyValuePair<string, Stack<Capable>> entry in pooled_capables)
        {
            Stack<Capable> stack = entry.Value;
            if (log) { Debug.Log($"(CapableBank) Destroying pooled capables in stack : {entry.Key}"); }
            while (stack.Count > 0)
            {
                Capable capable = stack.Pop();
                DebugManager.Instance?.GetDebuggable<PoolersDebug>()?.OnSleepyCapableDestroyed();
                if (capable == null) { continue; }
                Destroy(capable.gameObject);
            }
        }
        pooled_capables.Clear();
        if (log) { Debug.Log($"(CapableBank) All pooled capables are now destroyed and pooled_capables is cleared"); }
    }
    public void ClearSubSystemsCache(bool log)
    {
        // we clear the sub systems caches to be sure to destroy all capable gameobjects in the bank
        if (log) { Debug.Log($"(CapableBank) clearing anim layer bank"); }
        LayerBank.ClearCache(log);

        if (log) { Debug.Log($"(CapableBank) clearing collider bank"); }
        ColliderBank.Instance.ClearCache(log);
    }


    // GETTERS
    public bool TryGetLoadedCapable(string id, out Capable capable)
    {
        capable = GetLoadedCapable(id);
        return capable != null;
    }
    public bool TryGetFirstCapableWithPrefix(string prefix, out Capable capable)
    {
        capable = null;

        // we look for the capable with the given id in the pool of loaded capables
        foreach (KeyValuePair<string, Capable> kvp in loaded_capables)
        {
            if (kvp.Value == null) { continue; }
            if (kvp.Value.data == null) { continue; } // ? really useful ???
            capable = kvp.Value;
            if (World.Instance.DoesIDMatchPrefix(kvp.Key, prefix)) { return true; }
        }
        return false;
    }
    public Capable GetLoadedCapable(string id)
    {
        if (!loaded_capables.TryGetValue(id, out Capable capable)) { return null; }
        // if (capable == null) { loaded_capables.Remove(id); }
        return capable;
    }
    public Capable GetLoadedCapable(CapableData data)
    {
        return GetLoadedCapable(data.id);
    }
    public bool HasCapable(Capable capable)
    {
        // we check EVERYWHERE if we have this capable, loaded or in sleeping pools
        // -> means we check capables_in_bank because it contains all capables instantiated ever !
        return capables_in_bank.Contains(capable);
    }
    public List<Capable> GetAllLoadedCapables() { return loaded_capables.Values.ToList(); }
    public List<string> GetAllLoadedCapableIDs() { return loaded_capables.Keys.ToList(); }


#if UNITY_EDITOR
    [CustomEditor(typeof(CapableBank))]
    public class CapableBankEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            CapableBank bank = (CapableBank)target;

            if (GUILayout.Button("Debug Bank Details"))
            {
                bank.DebugBankDetails();
            }
            DrawDefaultInspector();
        }
    }

    private void DebugBankDetails()
    {
        if (pooled_capables == null) { Debug.LogWarning("(CapableBank) OMG try this at runtime you fool !"); return; }

        string debug = "";
        Dictionary<string, (int, int, int, int)> pools_stats = new Dictionary<string, (int, int, int, int)>();
        int total_pooled = 0;
        int total_problems = 0;
        foreach (string key in pooled_capables.Keys)
        {
            pools_stats[key] = GetPooledCapablesStatsOfStack(key);
            total_pooled += pools_stats[key].Item1;
        }
        debug += "POOLED CAPABLES : " + total_pooled;
        foreach (var kvp in pools_stats)
        {
            debug += "\n - ";
            if (kvp.Value.Item2 == 0 && kvp.Value.Item3 == 0 && kvp.Value.Item4 == 0)
            { debug += "[--OK--]".Green(); }
            else { debug += "[NOT-OK]".Red(); }

            debug += " stack '" + kvp.Key + "' : ";
            debug += $"   count : {kvp.Value.Item1}   |   " + $"nulls : {kvp.Value.Item4}".RedIf(kvp.Value.Item4 > 0);
            debug += $"   |   loaded : {kvp.Value.Item2}   |   ready : {kvp.Value.Item3}";

            total_problems += kvp.Value.Item2;
            total_problems += kvp.Value.Item3;
            total_problems += kvp.Value.Item4;
        }

        debug += "\n\nLOADED CAPABLES : " + loaded_capables.Count;
        foreach (var kvp in loaded_capables)
        {
            debug += "\n - ";
            if (kvp.Value == null) { debug += "[NULL]".Red(); }
            else
            {
                if (kvp.Value.Loaded) { debug += "loaded ".Green(); }
                else { debug += "------ ".Red(); total_problems++; }
                if (kvp.Value.Ready) { debug += "ready".Green(); }
                else { debug += "-----".Yellow(); total_problems++; }
            }
            debug += " " + kvp.Key;
            if (kvp.Value == null) { continue; }
            if (kvp.Value.GetCapacities().Count == 0) { continue; }
            debug += $" (connected to capacities {kvp.Value.GetCapacitiesIDsList()})";
        }

        Debug.Log($"(CapableBank) POOLER DETAILS : {total_problems} problems\n\n".AddColor(total_problems > 0 ? Color.red : Color.green) + debug + "\n\n");
    }
    private (int, int, int, int) GetPooledCapablesStatsOfStack(string stack)
    {
        // [SerializeField] protected Dictionary<string, Stack<Capacity>> pooled_capables;
        Stack<Capable> capables;
        if (!pooled_capables.TryGetValue(stack, out capables)) { Debug.LogError($"(CapableBank) Has no pooled stack of capacities with type {stack}"); return (0, 0, 0, 0); }
        int count = 0, loaded = 0, ready = 0, nulls = 0;
        foreach (Capable cap in capables)
        {
            count++;
            if (cap == null) { nulls++; continue; }
            if (cap.Loaded) { loaded++; }
            if (cap.Ready) { ready++; }
        }
        return (count, loaded, ready, nulls);
    }
#endif
}
