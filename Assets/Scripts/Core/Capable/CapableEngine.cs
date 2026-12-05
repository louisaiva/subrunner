#pragma warning disable 1998

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using Unity.VisualScripting;


#if UNITY_EDITOR
using UnityEditor;
#endif

public class CapableEngine : BSOD_System<CapableEngine>
{

    // SUB SYSTEMS
    private static TrashEngine _trash_engine;
    public static TrashEngine TrashEngine
    {
        get
        {
            if (_trash_engine != null) { return _trash_engine; }
            _trash_engine = LazyInstance.GetComponentInChildren<TrashEngine>(includeInactive: true);
            return _trash_engine;
        }
    }
    private static EcoEngine _eco_engine;
    public static EcoEngine EcoEngine
    {
        get
        {
            if (_eco_engine != null) { return _eco_engine; }
            _eco_engine = FindFirstObjectByType<EcoEngine>(FindObjectsInactive.Include);
            return _eco_engine;
        }
    }
    [SerializeField] private CapableLoader loader = new CapableLoader();
    public static CapableLoader Loader => Instance.loader;



    // CLASS VARIABLES
    [Header("Templates Capables data")]
    public Dictionary<string, CapableData> templates_capables_data = new Dictionary<string, CapableData>();
    public static void LoadTemplatesCapablesData()
    {
        if (!LazyInstance)
        {
            Debug.LogError("(CapableEngine) Can't load templates because we have no CapableEngine in scene...");
            return;
        }

        // load templates data
        if (!LazyInstance.templates_loaded)
        {
            LazyInstance.loadTemplatesCapablesData();
            Debug.Log($"(CapableEngine) Loaded {LazyInstance.templates_capables_data.Count} templates capables data");
        }
    }

    [Header("World Capables data")]
    public Dictionary<string, CapableData> world_capables_data = new Dictionary<string, CapableData>();
    private Dictionary<Type, List<CapableData>> cached_data_by_kind = new Dictionary<Type, List<CapableData>>();


    [Header("Outsiders data")] // won't exist later 
    private Dictionary<CapableData, Capable> outsiders_data = new Dictionary<CapableData, Capable>(); // dictionary of capables that are in the world but not handled (loaded/unloaded) by our system. in the future there will be zero, but for now we still have some of these when we start the game
    private HashSet<string> outsiders_ids = new HashSet<string>();

    [Header("Runtime IDs (hashs)")]
    private Dictionary<string, int> capables_hashs_by_ids = new Dictionary<string, int>();
    private Dictionary<int, string> capables_ids_by_hash = new Dictionary<int, string>();
    private int next_capable_hash = 1; // we start at 1 because 0 is the default value for non hashables (null, empty id, etc)


    [Header("State")]
    private bool world_data_loaded = false;

    [Header("Logs Awake")]
    public bool log_templates_data_loading = false;
    public bool log_world_data_loading = false;
    public bool log_awake_data_extended = false;
    public bool log_start_capacity_ownership = false;

    [Header("Logs Spawning / Switching")]
    public bool log_duplicating = false;
    public bool log_spawning = false;
    public bool log_item_switching = false;
    public bool hide_log_ownership_validation = true;

    [Header("Logs Loading / Unloading")]
    public bool hide_log_no_data_found = false;

    [Header("Logs Saving")]
    public bool log_saving = false;




    // EVENTS
    public Action<CapableData> OnCapableSpawned; // only first time a capable appear
    public Action<CapableData> OnCapableDespawning; // after this we MAY have no capable data stored anymore
    public Action<CapableData> OnCapableDestroyed; // after this we have no capable data stored anymore
    public Action<CapableData> OnCapableAppear; // =/= spawned bcz it works for items too. a dropped item appears BUT is was not spawned !
    public Action<CapableData> OnCapableDisappear; // despawned capables + grabbed items


    ///
    //
    /// 1. AWAKE & DATA LOADING
    //
    ///
    protected void Start()
    {
        SettingsManager.Instance.RegisterCallback("load_capables_per_frame", SetTasksPerFrame);
    }
    public override void OnDestroy()
    {
        SettingsManager.Instance.UnregisterCallback("load_capables_per_frame", SetTasksPerFrame);
        base.OnDestroy();
    }

    // SETTINGS CALLBACK
    private void SetTasksPerFrame(Setting setting) { loader.SetTaskPerRun((int)setting.Value); }


    // LOAD / UNLOAD WORLD DATA
    public override async Task LoadWorldData(string world_id, bool log)
    {
        if (log) { Debug.Log($"(CapableEngine) Loading world data for world_id: {world_id}"); }

        // registers to roomengine's capable room transfers
        RoomEngine.LazyInstance.OnCapableChangedRoom += HandleCapableChangedRoom;

        // load templates data
        if (!templates_loaded)
        {
            loadTemplatesCapablesData();
            if (log) { Debug.Log($"(CapableEngine) Loaded {templates_capables_data.Count} templates capables data"); }
        }

        // load world capables data
        LoadWorldCapablesData(world_id);
        if (log) { Debug.Log($"(CapableEngine) Loaded {world_capables_data.Count} world capables data"); }

        // detect capables that are not linked to a capable data in our system
        // and create an hash if it has an id
        detectCapablesOutsideOfSystem();
        if (log) { Debug.Log($"(CapableEngine) Detected {outsiders_data.Count} outsiders capables in the world"); }
        world_data_loaded = true;

        // finally we can load the sub systems
        await RoomEngine.DoorEngine.LoadWorldData(world_id, log);
        await MotorEngine.Instance.LoadWorldData(world_id, log);
        if (log) { Debug.Log($"(CapableEngine) Loaded DoorEngine & MotorEngine sub systems"); }

        TrashEngine.GatherExistingTrashes(ref world_capables_data, log);
        if (log) { Debug.Log($"(CapableEngine) Gathered existing trashes in TrashEngine"); }

        EcoEngine.LoadSpecies(log);
        if (log) { Debug.Log($"(CapableEngine) Loaded EcoEngine"); }

        await Task.Yield();

        if (log) { Debug.Log($"(CapableEngine) CAPABLE SYSTEM SUCCESSFULLY LOADED : {world_id}"); }
    }
    public override async Task UnloadWorldData(bool log)
    {
        // we DON'T unload the templates data since it is valid for all worlds
        RoomEngine.LazyInstance.OnCapableChangedRoom -= HandleCapableChangedRoom;

        if (log) { Debug.Log($"(CapableEngine) clearing sub systems cache"); }
        CapableBank.Instance.ClearSubSystemsCache(log); // clears AnimLayerBank, ColliderBank
        TrashEngine.ClearCache(log);
        EcoEngine.ClearCache(log);

        // we unload all loaded capables
        if (log) { Debug.Log($"(CapableEngine) clearing loaded capables data"); }
        // loaded_capables_data.Clear();
        loader.Clear();

        if (log) { Debug.Log($"(CapableEngine) destroying all loaded capables"); }
        CapableBank.Instance.DestroyAllCapablesInstantly(log);


        // we clear the world capables data, runtime ids, etc
        if (log) { Debug.Log($"(CapableEngine) clearing data"); }
        world_capables_data.Clear();
        cached_data_by_kind.Clear();
        capables_hashs_by_ids.Clear();
        capables_ids_by_hash.Clear();
        next_capable_hash = 1;

        // we clear the outsiders data (should be empty since they should not be in the world anymore, but just in case)
        outsiders_data.Clear();
        outsiders_ids.Clear();

        world_data_loaded = false;

        if (log) { Debug.Log($"(CapableEngine) CAPABLE SYSTEM SUCCESSFULLY UNLOADED"); }
    }


    // LOAD TEMPLATES & WORLD CAPABLES DATA
    private string templates_data_path = "data/templates/capables/";
    private bool templates_loaded = false;
    protected void loadTemplatesCapablesData()
    {
        // we empty the capables_data & runtime ids etc
        templates_capables_data = new Dictionary<string, CapableData>();
        string log_capables_details = "\n\n";

        // we load all the json files in the data path and get their kind
        string[] files = AppManager.LoadJsonsFromAssets(templates_data_path);
        // Dictionary<string, List<string>> json_by_kind = new Dictionary<string, List<string>>();
        foreach (string json in files)
        {
            CapableData data = SaveEngine.LoadCapableDataWithGoodKind(json);
            if (log_awake_data_extended) { Debug.Log($"(CapableEngine) Loading capable data template for '{data.id}' of type {data.GetType().Name}: \n{data.GetDetails()}"); }
            templates_capables_data.Add(data.id, data);
            log_capables_details += data.GetDetails() + "\n";
        }

        if (log_templates_data_loading) { Debug.Log("(CapableEngine) TEMPLATES CAPABLES DATA LOADED : " + templates_capables_data.Count + log_capables_details); }
        templates_loaded = true;
    }
    public void LoadWorldCapablesData(string world_id)
    {
        WorldSaveData world_save = SaveEngine.GetWorldSave(world_id);
        if (world_save == null)
        {
            Debug.LogWarning($"(CapableEngine) World save data not found for world_id: {world_id}. No world capables data loaded.");
            return;
        }

        // we empty the capables_data & runtime ids etc
        world_capables_data = new Dictionary<string, CapableData>();
        cached_data_by_kind = new Dictionary<Type, List<CapableData>>();
        capables_hashs_by_ids = new Dictionary<string, int>();
        capables_ids_by_hash = new Dictionary<int, string>();
        next_capable_hash = 1;
        string log_capables_details = "\n\n";

        // we load all the json files in the data path and get their kind
        List<CapableData> world_capables = world_save.capables;
        foreach (CapableData data in world_capables)
        {
            if (world_capables_data.ContainsKey(data.id))
            {
                Debug.LogWarning($"(CapableEngine) '{data.id}' of type {data.GetType().Name} was already added ! we skip it : \n{data.GetDetails()}");
                continue;
            }
            if (log_awake_data_extended) { Debug.Log($"(CapableEngine) Loading capable data for '{data.id}' of type {data.GetType().Name}: \n{data.GetDetails()}"); }
            world_capables_data.Add(data.id, data);
            add_to_cached_kind_dict(data);
            generate_runtime_id(data.id);
            log_capables_details += data.GetDetails() + "\n";

            // we add the id to the world unique ids registry to avoid generating the same id for another data
            World.LazyInstance.RegisterUniqueID(data.id);
        }

        if (log_world_data_loading) { Debug.Log("(CapableEngine) WORLD CAPABLES DATA LOADED : " + world_capables_data.Count + log_capables_details); }
    }
    private int generate_runtime_id(string id)
    {
        if (string.IsNullOrEmpty(id))
        {
            return 0;
        }

        // If already assigned, return existing value
        if (capables_hashs_by_ids.TryGetValue(id, out int existing))
        {
            return existing;
        }

        // Allocate new unique runtime id
        int new_hash = next_capable_hash++;
        capables_ids_by_hash[new_hash] = id;
        capables_hashs_by_ids[id] = new_hash;
        return new_hash;
        
    }
    private void remove_runtime_id(string id)
    {
        if (string.IsNullOrEmpty(id)) { return; }

        // If already assigned, return existing value
        if (!capables_hashs_by_ids.TryGetValue(id, out int hash)) { return; }
        capables_ids_by_hash.Remove(hash);
        capables_hashs_by_ids.Remove(id);
    }
    private void add_to_cached_kind_dict(CapableData data)
    {
        // first we convert type
        Type type = Type.GetType(data.kind);
        if (type == null) { return; }

        // then we add a new list if not already
        if (!cached_data_by_kind.ContainsKey(type)) { cached_data_by_kind[type] = new List<CapableData>(); }

        // then we add it
        cached_data_by_kind[type].Add(data);
    }
    private void remove_from_cached_kind_dict(CapableData data)
    {
        Type type = Type.GetType(data.kind);
        if (type == null) { return; }
        if (!cached_data_by_kind.ContainsKey(type)) { return; }
        if (!cached_data_by_kind[type].Contains(data)) { return; }
        cached_data_by_kind[type].Remove(data);

        if (cached_data_by_kind[type].Count == 0) { cached_data_by_kind.Remove(type); }
    }

    // outside of system capable detection
    private void detectCapablesOutsideOfSystem()
    {
        // we check for all active capables in hierarchy
        Capable[] already_existing_capables = FindObjectsByType<Capable>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        List<string> enabled_outsiders = new List<string>();
        List<Capable> to_remove_maybe = new List<Capable>();
        outsiders_data = new Dictionary<CapableData, Capable>();
        for (int i=0; i<already_existing_capables.Length; i++)
        {
            Capable capable = already_existing_capables[i];

            // checks if enabled (we only care about enabled outsiders)
            if (!capable.gameObject.activeInHierarchy) { to_remove_maybe.Add(capable); continue; }

            // check if it has a data
            if (capable.data == null) { continue; }
            if (string.IsNullOrEmpty(capable.data.id)) { continue; }
            if (capable.data.id == "cursor-1") { to_remove_maybe.Add(capable); continue; } // special case for the hacking cursor because we HATE it

            // we have an outsider !!
            enabled_outsiders.Add(capable.data.id);
            if (GetCapableHashFromID(capable.data.id) == 0) { generate_runtime_id(capable.data.id); } // generate a runtime id if this capable data was not already in our loaded data
            outsiders_data.Add(capable.data, capable);
            outsiders_ids.Add(capable.data.id);

            // we set the data's runtime capable ref to this capable since it's the one that is in the world
            capable.data.OnLoaded(capable);
        }

        if (log_world_data_loading && enabled_outsiders.Count > 0) { Debug.Log("(CapableEngine) OUTSIDERS DETECTED : " + enabled_outsiders.Count + "\n - " + string.Join("\n - ",enabled_outsiders)); }


        // we remove maybe the data of some outsiders (disabled + cursor)
        string log_removed = "";
        int removed_count = 0;
        for (int i=0; i<to_remove_maybe.Count; i++)
        {
            if (!remove_outsider_from_world(to_remove_maybe[i])) { continue; }
            log_removed += to_remove_maybe[i].data.id + "\n";
            removed_count++;
        }
        if (log_world_data_loading && removed_count > 0) { Debug.Log("(CapableEngine) OUTSIDERS REMOVED : " + removed_count + "\n - " + log_removed); }
    }
    private bool remove_outsider_from_world(Capable capable)
    {
        if (capable.data == null) { return false; }
        if (string.IsNullOrEmpty(capable.data.id)) { return false; }

        // we check if we have the id in the system
        if (!world_capables_data.ContainsKey(capable.data.id)) { return false; }
        CapableData data = world_capables_data[capable.data.id];

        // we verify that the id is not already in a room, if yes we don't want to remove the data
        // since we will need it when the room are loaded.
        if (ChunkEngine.Instance.IsInAChunk(data.id)) { return false; }

        // we remove the grabbed items since they don't have a room
        if (data is ItemData item_data && item_data.is_grabbed) { return false; }

        // we remove the data from the world data, runtime ids, etc
        world_capables_data.Remove(data.id);
        int hash = GetCapableHashFromID(data.id);
        if (hash != 0)
        {
            capables_ids_by_hash.Remove(hash);
            capables_hashs_by_ids.Remove(data.id);
        }
        return true;
    }



    ///
    //
    /// 2. TEMPLATES & LINKS VALIDATION
    //
    ///

    // TEMPLATES
    /// <summary>
    /// duplicates a data from a template
    /// (useful for spawning capables)
    /// </summary>
    /// <param name="base_data"></param>
    /// <returns></returns>
    public CapableData DuplicateTemplate(string template)
    {
        // we get the base data
        if (!HasTemplate(template))
        {
            if (!hide_log_no_data_found || log_duplicating) { Debug.LogWarning("(CapableSystem - DuplicateTemplate) Template capable data not found for id: " + template); }
            return null;
        }

        // 1. we duplicate the data into new data
        ICapableData base_data = templates_capables_data[template];
        CapableData new_data = base_data.Duplicate() as CapableData;
        new_data.id = World.Instance.GenerateUniqueID(base_data.id);
        populate_data_and_switch_templates_for_ids(ref new_data);

        // generate a hash
        generate_runtime_id(new_data.id);

        // we add the new_data to the world data list
        world_capables_data.Add(new_data.id, new_data);
        add_to_cached_kind_dict(new_data);


        // 2. we spawn capacities from this new data
        for (int i = 0; i < new_data.capacities_ids.Count; i++)
        {
            string capa_template = new_data.capacities_ids[i];
            CapacityEngine.Instance.CreateCapacity(capa_template, new_data); // this replace the capacity id in the entity data
        }

        if (log_duplicating) { Debug.Log($"(CapableEngine) Duplicated {template} data to {new_data.id} \n {new_data.GetDetails()}"); }


        return new_data;
    }

    private void populate_data_and_switch_templates_for_ids(ref CapableData data)
    {
        // todo : maybe make a wrapper virtual method in CapableData so any data can apply some
        // todo : logic OnCreation or something

        // here we check if we have a SpawnEggData then we can populate it randomly
        if (data is SpawnEggData sdata && sdata.IsEmpty()) { SpawnEgg.CreateRandomEgg(ref sdata); }

        // empty package needs to be populated
        if (Type.GetType(data.kind).IsAssignableFrom(typeof(Package)) && data.inventory != null && data.inventory.ItemsCount() == 0)
        {
            Package.PopulateEmptyBox(ref data);
            // ! this needs to be before the template to runtime ids conversion so we populate with templates directly
        }

        // here we check if there also are some templates items in the inventory
        if (data.inventory != null && data.inventory.ItemsCount() > 0)
        {
            foreach (ItemPoolData pool in data.inventory.item_pools_data)
            {
                foreach (ItemStackData stack in pool.stacks_data)
                {
                    if (stack.Count == 0) { continue; }
                    if (!stack.items_ids[0].IsPrefix()) { continue; } // this is a real world id !
                    // else we need to create a template for this item
                    List<string> world_item_ids = new List<string>();
                    for (int i = 0; i < stack.Count; i++)
                    {
                        CapableData item = DuplicateTemplate(stack.items_ids[i]);
                        world_item_ids.Add(item.id);
                    }
                    stack.SetWorldIDs(world_item_ids);
                }
            }
        }
    }

    public CapableData DuplicateExistingData(CapableData base_data)
    {
        // 1. we duplicate the data into new data
        CapableData new_data = base_data.Duplicate() as CapableData;
        new_data.id = World.Instance.GenerateUniqueID(base_data.id);

        // generate a hash
        generate_runtime_id(new_data.id);

        // we add the new_data to the world data list
        world_capables_data.Add(new_data.id, new_data);
        add_to_cached_kind_dict(new_data);

        // 2. we spawn capacities from this new data
        for (int i = 0; i < new_data.capacities_ids.Count; i++)
        {
            string capa_template = new_data.capacities_ids[i];
            CapacityEngine.Instance.CreateCapacityFromExistingOne(capa_template, new_data); // this replace the capacity id in the entity data
        }

        if (log_duplicating) { Debug.Log($"(CapableEngine) Duplicated existing data for id {base_data.id} to {new_data.id} \n {new_data.GetDetails()}"); }


        return new_data;
    }

    /// <summary>
    /// This method DO NOT add the capable data to the world !
    /// But np it duplicates the data
    /// </summary>
    /// <param name="template"></param>
    /// <returns></returns>
    public CapableData GetTemplateData(string template)
    {
        // we get the base data
        if (!templates_capables_data.ContainsKey(template))
        {
            if (!hide_log_no_data_found || log_duplicating) { Debug.LogWarning("(CapableSystem - GetTemplateData) Template capable data not found for id: " + template); }
            return null;
        }

        // we duplicate the data into new data
        ICapableData base_data = templates_capables_data[template];
        return (CapableData)base_data.Duplicate();
    }


    // LINKS VALIDATION
    /// <summary>
    /// verifies that the capable data and capacity data are correctly linked together
    /// (ex : the capacity data has the right capable_id,
    /// the capable data has the capacity id in its list, etc)
    /// </summary>
    /// <param name="entity_data">the capable data to validate</param>
    /// <param name="cap_data">the capacity data to validate</param>
    /// <param name="repair">whether to attempt to repair any issues found</param>
    /// <param name="repair_removes_duplicates">whether the repaire should remove capacity_id inside capable_data for duplicates (/!\\ could remove the capacity for those duplicates capables)</param>
    /// <returns>bool whether the links are valid</returns>
    public bool ValidateOwnershipLinks(CapableData entity_data, CapacityData cap_data, bool repair = true, bool repair_removes_duplicates = false)
    {
        // basic guards
        if (entity_data == null || cap_data == null)
        {
            if (!hide_log_ownership_validation) { Debug.LogWarning("(CapableSystem - ValidateOwnershipLinks) entity_data or cap_data is null."); }
            return false;
        }
        if (string.IsNullOrEmpty(entity_data.id) || string.IsNullOrEmpty(cap_data.id))
        {
            if (!hide_log_ownership_validation) { Debug.LogWarning($"(CapableSystem - ValidateOwnershipLinks) Invalid ids. entity='{entity_data?.id}', capacity='{cap_data?.id}'."); }
            return false;
        }

        // first we check if the links are ok as they are
        bool forward_ok = entity_data.capacities_ids != null && entity_data.capacities_ids.Contains(cap_data.id);
        bool reverse_ok = cap_data.owner_id == entity_data.id;

        // check for duplicates : we should not have any other capable owning this capacity
        List<CapableData> duplicate_owners = new List<CapableData>();
        foreach (KeyValuePair<string, CapableData> pair in world_capables_data)
        {
            CapableData other = pair.Value;
            if (other == null || other.id == entity_data.id || other.capacities_ids == null) { continue; }
            if (other.capacities_ids.Contains(cap_data.id)) { duplicate_owners.Add(other); }
        }
        bool duplicates_ok = duplicate_owners.Count == 0;

        // if everything is ok, we return true !!
        if (forward_ok && reverse_ok && duplicates_ok) { return true; }
        if (!repair)
        {
            if (!hide_log_ownership_validation) { Debug.LogWarning($"(CapableSystem - ValidateOwnershipLinks) Ownership links are not valid for capacity '{cap_data.id}' and capable '{entity_data.id}', and repair is disabled. forward_ok={forward_ok}, reverse_ok={reverse_ok}, duplicates_ok={duplicates_ok}, duplicate_owners=[{string.Join(", ", duplicate_owners.ConvertAll(d => d.id))}]\n{entity_data.GetDetails()}\n{cap_data.GetDetails()}"); }
            return false;
        }

        // else we try to repair

        // repairs
        if (entity_data.capacities_ids == null) { entity_data.capacities_ids = new List<string>(); }
        if (!entity_data.capacities_ids.Contains(cap_data.id)) { entity_data.capacities_ids.Add(cap_data.id); }
        if (cap_data.owner_id != entity_data.id) { cap_data.owner_id = entity_data.id; }

        // remove duplicate ownership from other capables
        if (repair_removes_duplicates) { for (int i = 0; i < duplicate_owners.Count; i++) { duplicate_owners[i].capacities_ids.Remove(cap_data.id); } }

        // final check after repair
        bool is_fixed = ValidateOwnershipLinks(entity_data, cap_data, repair: false); // repair is false so no infinite loop !
        if (!is_fixed && !hide_log_ownership_validation) { Debug.LogWarning($"(CapableSystem - ValidateOwnershipLinks) Failed to repair ownership for capacity '{cap_data.id}' and capable '{entity_data.id}'.\n{entity_data.GetDetails()}\n{cap_data.GetDetails()}"); }
        return is_fixed;
    }
    public bool ValidateAllOwnershipLinks(bool repair = false)
    {
        // we prepare for logging
        bool old_hide_log = hide_log_ownership_validation;
        hide_log_ownership_validation = true; // disable validation logs since we will log them all at the end in a summary
        string log_summary = "";

        // initialize counters for summary log
        int total_links = 0;
        int broken_links = 0;
        int fixed_links = 0;
        int orphan_capacities = 0;

        // we go through all capables and their capacities and validate the links
        List<CapableData> capables_inspected = new List<CapableData>();
        List<CapacityData> capacities_inspected = new List<CapacityData>();
        foreach (KeyValuePair<string, CapableData> pair in world_capables_data)
        {
            CapableData capable_data = pair.Value;
            string entity_id = capable_data.id;
            if (capable_data == null || capable_data.capacities_ids == null) { continue; }
            capables_inspected.Add(capable_data);
            for (int i = 0; i < capable_data.capacities_ids.Count; i++)
            {
                total_links++; // we have a link ! we don't know if it's valid or not yet but we count it for the summary log

                // try to get the data
                string cap_id = capable_data.capacities_ids[i];
                CapacityData cap_data = CapacityEngine.Instance.GetCapacityDataFromID(cap_id);
                if (cap_data == null)
                {
                    // no capacity data found, so it's a broken link
                    broken_links++;
                    log_summary += $"\n  - (broken) {entity_id} -> {cap_id} : capacity data not found";
                    continue;
                }

                // we have the data, we can validate the links
                capacities_inspected.Add(cap_data);
                if (ValidateOwnershipLinks(capable_data, cap_data, repair: false)) { continue; } // if the links are ok, we do nothing

                // else we have a broken link
                broken_links++;
                bool forward_ok = capable_data.capacities_ids.Contains(cap_id);
                bool reverse_ok = cap_data.owner_id == entity_id;
                if (!repair)
                {
                    log_summary += $"\n  - (broken) {entity_id} -> {cap_id} : forward_ok={forward_ok}, reverse_ok={reverse_ok}{((forward_ok && reverse_ok) ? ", DUPLICATES FOUND !!! " : "")} - (not fixed since repair is disabled)";
                    continue;
                }

                // we try to repair the link
                bool is_fixed = ValidateOwnershipLinks(capable_data, cap_data, repair: true);
                forward_ok = capable_data.capacities_ids.Contains(cap_id);
                reverse_ok = cap_data.owner_id == entity_id;
                if (is_fixed)
                {
                    fixed_links++;
                    log_summary += $"\n  - (fixed) {entity_id} -> {cap_id} : forward_ok={forward_ok}, reverse_ok={reverse_ok}{((forward_ok && reverse_ok) ? ", DUPLICATES FOUND !!! " : "")}";
                }
                else
                {
                    log_summary += $"\n  - (broken) {entity_id} -> {cap_id} : forward_ok={forward_ok}, reverse_ok={reverse_ok}{((forward_ok && reverse_ok) ? ", DUPLICATES FOUND !!! " : "")} - (FAILED TO FIX !!!)";
                }
            }
        }

        // we go through all capacities in CapacityEngine world's capacities to check if we have orphan capacities
        foreach (KeyValuePair<string, CapacityData> pair in CapacityEngine.Instance.world_capacities_data)
        {
            CapacityData cap_data = pair.Value;
            string cap_id = cap_data.id;
            if (cap_data == null) { continue; }
            if (capacities_inspected.Contains(cap_data)) { continue; } // we already inspected this capacity through its capable ownership, so we skip it

            // we have an orphan capacity that is not owned by any capable, which is a broken link
            broken_links++;
            orphan_capacities++;
            log_summary += $"\n  - (orphan) ORPHAN CAPACITY {cap_id} : no capable owns this capacity (their capable is {cap_data.owner_id}, is it in the world ? {(world_capables_data.ContainsKey(cap_data.owner_id) ? "YES" : "NO")})";
        }

        // we restore the log state
        hide_log_ownership_validation = old_hide_log;

        // we log the summary
        int broken_percentage = (total_links > 0) ? (broken_links * 100 / total_links) : 0;
        int final_broken_links = broken_links - fixed_links; // we count the fixed links as valid for the summary

        if (log_start_capacity_ownership) { Debug.Log($"(CapableEngine){get_links_details(broken_links, total_links, broken_percentage, fixed_links, orphan_capacities)}\n{log_summary}"); }
        if (log_start_capacity_ownership) { Debug.Log($"(CapableEngine) Ownership links validation check done for loaded world data. Total links={capables_hashs_by_ids.Count}, outsiders={outsiders_data.Count}"); }

        return final_broken_links == 0;
    }
    private string get_links_details(int broken_links, int total_links, int broken_percentage, int fixed_links, int orphan_capacities)
    {
        Color broken = broken_percentage == 0 ? Color.green :
                        broken_percentage < 25 ? Color.lightGreen :
                        broken_percentage < 50 ? Color.yellow :
                        broken_percentage < 75 ? Color.orange :
                        broken_percentage < 85 ? Color.orangeRed :
                        Color.red;

        int fixed_perc = (broken_links > 0) ? (fixed_links * 100 / broken_links) : 0;
        Color fixed_ = fixed_perc < 10 ? Color.red :
                        fixed_perc < 25 ? Color.orangeRed :
                        fixed_perc < 50 ? Color.orange :
                        fixed_perc < 75 ? Color.yellow :
                        fixed_perc < 99 ? Color.lightGreen :
                        Color.green;

        Color orphans = orphan_capacities == 0 ? Color.green :
                        orphan_capacities < 10 ? Color.lightGreen :
                        Color.yellow;

        string debug = "";
        debug += "      LINKS BROKEN : " + $"{broken_links}/{total_links} ({broken_percentage}%)".AddColor(broken) + "      |";
        if (fixed_links > 0) { debug += "      FIXED : " + $"{fixed_links}/{broken_links}".AddColor(fixed_) + "      |"; }
        debug += "      ORPHAN CAPACITIES : " + $"{orphan_capacities}      ".AddColor(orphans);
        return debug;
    }






    ///
    //
    /// 3. SPAWNING & METAMORPHOSING
    //
    ///

    // SPAWNING CAPABLES
    // ? should we rather return a CapableLoadTask (more consistent with other methods)
    public async Task<Capable> SpawnTemplateAsync(string template, bool asap = false, Action<Capable> on_spawned_callback = null)
    {
        // duplicating template
        CapableData data = DuplicateTemplate(template);
        if (data == null)
        {
            Debug.LogError($"(CapableSystem - SpawnCapableAsync) Failed to spawn capable '{template}'. Data is null.");
            return null;
        }
        return await SpawnCapableAsync(data,asap, on_spawned_callback);
    }
    public async Task<Capable> SpawnCapableAsync(CapableData data, bool asap = false, Action<Capable> on_spawned_callback = null)
    {
        if (log_spawning) { Debug.Log($"(CapableEngine) Spawning {data.id} entity"); }
        CapableLoadTask task = loader.AskLoadCapable(data.id, asap);
        while (!task.IsDone) { await Task.Yield(); }
        if (!task.IsSuccessful)
        {
            Debug.LogError($"(CapableSystem - SpawnCapableAsync) Task did not success for spawning '{data.id}' : {task.GetDetails()}");
            return null;
        }

        Capable capable = CapableBank.Instance.GetLoadedCapable(task.ID);
        if (capable == null)
        {
            Debug.LogError($"(CapableSystem - SpawnCapableAsync) Task was successful for spawning '{data.id}' but capable is null wtf ? : {task.GetDetails()}");
            return null;
        }

        // now we can fire the events for spawning
        OnCapableAppear?.Invoke(data);
        OnCapableSpawned?.Invoke(data);
        WorldLogger.Log("(CapableEngine) Async Spawned " + data.id);
        if (log_spawning) { Debug.Log($"(CapableEngine) Async Spawned {data.id}"); }
        
        if (on_spawned_callback != null) { on_spawned_callback(capable); }
        
        return capable;
    }
    /* public Capable SpawnCapable(string template)
    {
        if (!HasTemplate(template))
        {
            if (log_spawning) { Debug.LogError($"(CapableSystem - SpawnCapable) '{template}' is not a valid template for entity spawning."); }
            return null;
        }
        return SpawnCapable(DuplicateTemplate(template));
    } */
    /* public Capable SpawnCapable(CapableData data)
    {
        if (data == null)
        {
            if (log_spawning) { Debug.LogError($"(CapableSystem - SpawnCapable) Failed to spawn capable. Data is null."); }
            return null;
        }

        // 1. we load the new spawned capable & set position
        Capable spawned_capable = LoadCapable(data.id);
        if (spawned_capable == null)
        {
            Debug.LogError($"(CapableSystem - SpawnCapable) Spawned capable is null for data : {data}");
            return null;
        }

        // 2. we fire events
        OnCapableAppear?.Invoke(data);
        OnCapableSpawned?.Invoke(data);
        WorldLogger.Log("(CapableEngine) Spawned " + data.id);
        if (log_spawning) { Debug.Log($"(CapableEngine) Spawned {data.id}"); }

        // 3. we return the spawned capable
        return spawned_capable;
    } */

    // DESPAWNING
    public async Task DespawnCapableAsync(string id, bool destroy_data = true)
    {
        CapableData cdata = GetCapableDataFromID(id);
        if (cdata == null) { return; }
        await DespawnCapableAsync(cdata, destroy_data);
    }
    public async Task DespawnCapableAsync(Capable capable, bool destroy_data = true)
    {
        CapableData cdata = capable.data;
        if (cdata == null) { return; }
        await DespawnCapableAsync(cdata, destroy_data);
    }
    public async Task DespawnCapableAsync(CapableData cdata, bool destroy_data = true)
    {
        // fire events (first of all so capable is well removed from chunk engine :D)
        OnCapableDisappear?.Invoke(cdata);
        OnCapableDespawning?.Invoke(cdata);

        if (cdata is ItemData idata && idata.is_grabbed)
        {
            Item item = idata.Capable as Item; 
            Capable holder = item?.Holder;
            if (holder != null && item != null) { holder.Inventory.Drop(item, on_ground:false); }
            else { Debug.LogError($"(CapableEngine) will {(destroy_data ? "destroy" : "despawn")} item {idata.id} which is grabbed but we could not make it be dropped because either its capable was not loaded either we could not acces ItemHolder."); }
        }

        if (cdata.kind != "Perso")
        {
            // we also need to despawn all their inventory
            List<string> items_ids = new List<string>();
            if (cdata.Capable != null && cdata.Capable.Inventory != null && cdata.Capable.Inventory.Count > 0)
            {
                items_ids.AddRange(cdata.Capable.Inventory.GetAllItems().ConvertAll(i => i.data.id));
            }
            else if (cdata.inventory != null) { items_ids.AddRange(cdata.inventory.GetAllItemsIds()); }
            for (int i=0; i<items_ids.Count; i++) { DespawnCapableAsync(items_ids[i], destroy_data); }
            if (log_spawning) { Debug.Log($"(CapableEngine) Despawned {cdata.id} and its inventory of {items_ids.Count} items : {string.Join(", ", items_ids)}"); }
        }

        // then we unload the capable
        CapableUnloadTask task = loader.AskUnloadCapable(cdata.id, asap:true);
        while (!task.IsDone) { await Task.Yield(); }
        
        WorldLogger.Log("(CapableEngine) Despawned & Unloaded" + cdata.id);

        if (!destroy_data) { return; }
        // ! HERE WE DESTROY THE DATA -> means the capable is never coming back to life, we don't need the data anymore


        // ? here we also despawn the capacities ?
        foreach (string capacity_id in cdata.capacities_ids)
        {
            CapacityEngine.Instance.DespawnCapacityAsync(capacity_id);
            // todo : use async method here also ???
        }

        // remove it from the world_data dict
        world_capables_data.Remove(cdata.id);
        remove_from_cached_kind_dict(cdata);
        remove_runtime_id(cdata.id);
        World.Instance.UnregisterUniqueID(cdata.id);
        OnCapableDestroyed?.Invoke(cdata);
        WorldLogger.Log("(CapableEngine) Destroyed " + cdata.id);
    }

    // TURN CAPABLE TO ITEM
    public async void TurnToItemAsync(Capable capable, string item_template, string anim_capacity_to_play="idle")
    {
        // we check that this is a TurnableIntoItem capable
        TurnableIntoItem turnable = capable as TurnableIntoItem;

        // 1. DROP ALL ITEMS
        if (capable.Inventory != null && capable.Inventory.Count > 0)
        {
            // we make the capable drop all its items and we wait for it to be done
            capable.DropAllItems(turnable?.DropParameters);
        }

        // 2. SAVE CAPABLE DATA
        capable.SaveInstanceData();
        CapableData capable_data = capable.data;
        List<Force> forces = new List<Force>((capable as Movable)?.GetForces() ?? new List<Force>()); // duplicate the forces

        // 3. SPAWN THE ITEM DATA
        ItemData item_data = DuplicateTemplate(item_template) as ItemData;
        item_data.InitFromCapable(capable_data, turnable?.ItemDataInfo); // we transfer some of the capable data to the item data (ex : position, orientation, tag, skin if we have anim_data, etc)

        // 5. SPAWN THE ITEM
        Item item = await SpawnCapableAsync(item_data) as Item;
        if (item == null) { Debug.LogError($"(CapableSystem - Turning) Switching {capable.ID} to item did not work ??? resulting item is null :/ {item}"); }
        if (log_item_switching) { Debug.Log($"(CapableSystem - Turning) Switched {capable.ID} to item {item.ID} \n - Capable data : \n{capable_data.GetDetails()} \n - Item data : \n{item_data.GetDetails()}"); }
        item.AnimPlayer.Play(anim_capacity_to_play);

        // 6. TRANSFER FORCES
        item.SetForces(forces);

        // 4. DESPAWN THE CAPABLE
        capable.AnimPlayer.Hide();
        await DespawnCapableAsync(capable_data);
    }
    public async void TurnToSomethingAsync(Capable capable, string template_for_new_capable)
    {
        // we check that this is a TurnableIntoSomething capable
        TurnableIntoSomething turnable = capable as TurnableIntoSomething;

        // 1. DROP ALL ITEMS
        if (capable.Inventory != null && capable.Inventory.Count > 0)
        {
            // we make the capable drop all its items and we wait for it to be done
            capable.DropAllItems(turnable?.DropParameters);
        }

        // 2. SAVE CAPABLE DATA
        capable.SaveInstanceData();
        CapableData capable_data = capable.data;
        List<Force> forces = new List<Force>((capable as Movable)?.GetForces() ?? new List<Force>()); // duplicate the forces

        // 3. CREATE THE SOMETHING DATA
        CapableData new_capable_data = DuplicateTemplate(template_for_new_capable);
        if (new_capable_data == null)
        {
            if (log_item_switching || log_spawning) { Debug.LogError($"(CapableSystem - Turning) Failed to switch {capable.ID} to {template_for_new_capable}. Template data not found."); }
            return;
        }
        new_capable_data.position = capable_data.Position;

        // 4. SPAWN THE SOMETHING
        Capable new_capable = await SpawnCapableAsync(new_capable_data);
        if (new_capable == null) { Debug.LogError($"(CapableSystem - Turning) Switching {capable.ID} to something did not work ??? resulting new_capable is null :/ {new_capable}"); }
        if (log_item_switching) { Debug.Log($"(CapableSystem - Turning) Switched {capable.ID} to something {new_capable?.ID} \n - Capable data : \n{capable_data.GetDetails()} \n - Something data : \n{new_capable_data?.GetDetails()}"); }


        // 6. TRANSFER FORCES
        if (new_capable is Movable movable) { movable.SetForces(forces); }

        // 5. DESPAWN THE CAPABLE
        capable.AnimPlayer.Hide();
        await DespawnCapableAsync(capable_data);
    }





    ///
    //
    /// 4. LOADING
    //
    ///


    // LOAD CAPABLES
    /// <summary>
    /// This method is not loading the capables directly, but asks the
    /// loader to load them. Then the loader will do its job and load
    /// them in a near future (or far one, depends on your specs)
    /// </summary>
    /// <param name="capables_ids">the IDs of the capables to load</param>
    public CapableLoadTask LoadCapableAsync(string capable_id, bool asap=false) => loader.AskLoadCapable(capable_id, asap:asap);
    public List<CapableLoadTask> LoadCapablesAsync(List<string> capables_ids) => loader.AskLoadCapables(capables_ids);
    public List<CapableLoadTask> LoadCapablesAsync(List<string> capables_ids, Action<Loader.LoadTask> on_success_callback) => loader.AskLoadCapables(capables_ids, on_success_callback);
    [Obsolete("Use Async method instead")]
    public Capable LoadCapable(string id) => loader.LoadCapableImmediately(id);
    /// <summary>
    /// This method either loads instantly the capable if the
    /// id corresponds to a valid world CapableData ; either
    /// instantly duplicates and load an entity corresponding to the
    /// template. If the parameter is not a template and not valid world id,
    /// then it will break and return null I mean wtf are you even doing
    /// at this point please
    /// check YOUR code it is not MY problem ye dude it works on my machine.
    /// This method is NOT firing OnCapableAppear & OnCapableSpawned events, if you
    /// don't know what they means, you should rather use SpawnCapable instead
    /// </summary>
    /* public Capable LoadCapableOrTemplate(string id_or_template)
    {
        if (id_or_template.IsPrefix())
        {
            if (!templates_capables_data.ContainsKey(id_or_template))
            {
                Debug.LogError($"(CapableSystem - LoadCapableInstantly) '{id_or_template}' is not a valid capable template.");
                return null;
            }
            CapableData data = DuplicateTemplate(id_or_template);
            if (data == null)
            {
                Debug.LogError($"(CapableSystem - LoadCapableInstantly) Failed to duplicate capable template '{id_or_template}'. Data is null.");
                return null;
            }
            id_or_template = data.id;
        }
        return LoadCapable(id_or_template);
    } */



    // UNLOAD CAPABLES
    // public void UnloadCapable(string id) => loader.UnloadCapableImmediately(id);
    /// <summary>
    /// same as LoadCapablesAsync(),
    /// this method is not unloading the capables directly,
    /// the loader will unload these soon I hope
    /// </summary>
    /// <param name="capables_ids">the IDs of the capables to unload</param>
    public List<CapableUnloadTask> UnloadCapablesAsync(List<string> capables_ids) => loader.AskUnloadCapables(capables_ids);



    ///
    //
    /// 4.2. CALLBACKS
    //
    ///

    // ROOM EVENTS
    private void HandleCapableChangedRoom(string capid, RoomData rdata)
    {
        if (!world_capables_data.TryGetValue(capid, out CapableData cdata)) { return; }
        cdata.OnChangedRoom(rdata);
    }

    // ITEMS EVENTS
    public void OnItemDropped(Item item) { OnCapableAppear?.Invoke(item.data); }
    public void OnItemGrabbed(Item item) { OnCapableDisappear?.Invoke(item.data); }



    ///
    //
    /// 5. UPDATE & UPDATING DATA
    //
    ///

    // UPDATE
    private float _update_positions_timer = 0f;
    private float update_positions_interval = 1f;
    private void Update()
    {
        // run loader tasks
        loader.Update();

        if (!world_data_loaded) { return; }

        // we update the positions of the loaded capables
        _update_positions_timer += Time.deltaTime;
        if (_update_positions_timer < update_positions_interval) { return; }
        _update_positions_timer = 0f;
        update_loaded_capables_positions();
    }
    private void update_loaded_capables_positions()
    {

        foreach (KeyValuePair<string, CapableData> pair in loader.loaded_capables_data)
        {
            string id = pair.Key;
            CapableData data = pair.Value;
            Capable capable = CapableBank.Instance.GetLoadedCapable(id);
            if (capable == null) { continue; }
            try
            {
                data.SetPosition(capable.transform.position);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"(CapableSystem - update_loaded_capables_positions) Failed to update position for capable {id}. capable is {capable}, data is {data}, capable transform is {(capable?.transform == null ? "null" : capable.transform.position)} \n Exception: {e}");
            }
        }
    }





    ///
    //
    /// 6. GETTERS & OTHERS
    //
    ///


    // GETTERS
    public bool HasLoadedCapableData(string id) { return loader.loaded_capables_data.ContainsKey(id); }
    public int GetCapableHashFromID(string id)
    {
        return capables_hashs_by_ids.TryGetValue(id, out int hash) ? hash : 0;
    }
    public string GetCapableIDFromHash(int hash)
    {
        return capables_ids_by_hash.TryGetValue(hash, out string id) ? id : null;
    }
    public Dictionary<CapableData, Capable> GetOutsidersWorldCapablesData()
    {
        return outsiders_data;
    }
    public bool IsOutsider(string id) { return outsiders_ids.Contains(id); }
    public bool TryGetOutsider(string id, out Capable capable)
    {
        capable = null;
        if (!IsOutsider(id)) { return false; }
        foreach (KeyValuePair<CapableData, Capable> pair in outsiders_data)
        {
            CapableData data = pair.Key;
            if (data.id == id)
            {
                capable = pair.Value;
                return true;
            }
        }
        return false;
    }
    public List<CapableData> GetCapablesDataFromIDs(List<string> ids)
    {
        List<CapableData> data_list = new List<CapableData>();
        for (int i = 0; i < ids.Count; i++)
        {
            string id = ids[i];
            if (!world_capables_data.ContainsKey(id))
            {
                if (!hide_log_no_data_found) { Debug.LogWarning("(CapableSystem - GetCapablesDataFromIDs) Capable data not found for id: " + id); }
                continue;
            }
            data_list.Add(world_capables_data[id]);
        }
        return data_list;
    }
    public bool IsMovable(string id)
    {
        // todo : optimizable with GameManager.IsKind(id.GetPrefix(),"Movable") <-- needs GameManager/WorldManager to store a dict of type per ids
        if (!world_capables_data.TryGetValue(id, out CapableData data))
        {
            if (!hide_log_no_data_found) { Debug.LogWarning("(CapableSystem - IsMovable) Capable data not found for id: " + id); }
            return false;
        }

        return GameManager.IsKind(data.kind,"Movable");
    }
    public CapableData GetCapableDataFromID(string id)
    {
        if (!world_capables_data.TryGetValue(id, out CapableData data))
        {
            if (!hide_log_no_data_found) { Debug.LogWarning("(CapableSystem - GetCapableDataFromID) Capable data not found for id: " + id); }
            return null;
        }
        return data;
    }
    public Vector2 GetCapablePosition(string id)
    {
        // check if loaded then we return the position of the transform (more precise and up to date)
        if (HasLoadedCapableData(id))
        {
            Capable capable = CapableBank.Instance.GetLoadedCapable(id);
            if (capable != null) { return capable.transform.position; }
        }
        else if (TryGetOutsider(id, out Capable outsider)) // if loaded & outsider we can't use the bank, so we use this
        {
            return outsider.transform.position;
        }

        // else return the position from the data (may be outdated)
        CapableData data = GetCapableDataFromID(id);
        if (data == null) { return Vector2.zero; }
        return data.position;
    }
    public List<CapableData> GetWorldCapableMatchingTemplate(string template)
    {
        List<CapableData> entities = new List<CapableData>();
        foreach (KeyValuePair<string,CapableData> kvp in world_capables_data)
        {
            if (kvp.Key.GetPrefix() != template) { continue; }
            entities.Add(kvp.Value);
        }
        return entities;
    }
    public List<CapableData> GetWorldCapableByKind(Type type)
    {
        if (!cached_data_by_kind.ContainsKey(type)) { return null; }
        List<CapableData> entities = new List<CapableData>(cached_data_by_kind[type]);
        return entities;
    }
    public Type GetCapableType(string id)
    {
        if (HasTemplate(id.GetPrefix())) { return Type.GetType(templates_capables_data[id.GetPrefix()].kind); }

        CapableData data = GetCapableDataFromID(id);
        if (data == null) { return null; }
        Type type = Type.GetType(data.kind);
        return type;
    }
    public bool HasTemplate(string template) => templates_capables_data.ContainsKey(template);

    // doors
    public List<DoorData> GetWorldDoorsData()
    {
        List<DoorData> doors_data = new List<DoorData>();
        foreach (KeyValuePair<string, CapableData> pair in world_capables_data)
        {
            CapableData data = pair.Value;
            if (data is not DoorData door_data) { continue; }
            doors_data.Add(door_data);
        }
        return doors_data;
    }

    // debug details
    public string GetWorldCapablesInfo()
    {
        string details = $"CAPABLES (loaded / total) : {loader.loaded_capables_data.Count} / {world_capables_data.Count}";
        string capdetails = "";
        foreach (KeyValuePair<string,CapableData> kvp in world_capables_data)
        {
            capdetails = kvp.Key + " - ";
            capdetails += kvp.Value.room + " - ";
            capdetails += kvp.Value.Position;

            if (loader.loaded_capables_data.ContainsKey(kvp.Key)) { capdetails += " : LOADED"; }
            details += "\n  " + capdetails;
        }

        return details;
    }



    ///
    //
    /// 7. STATIC GETTERS & SAVE ENGINE HELPERS
    //
    ///
    public static List<CapableData> LoadWorldCapablesData(string world_id, List<string> capables_ids)
    {
        if (string.IsNullOrEmpty(world_id) || capables_ids == null || capables_ids.Count <= 0) { return new List<CapableData>(); }
        WorldSaveData save = SaveEngine.GetWorldSave(world_id);
        if (save == null) { return new List<CapableData>(); }

        List<CapableData> capables_data = new List<CapableData>();
        foreach (CapableData data in save.capables)
        {
            if (data == null) { continue; }
            if (!capables_ids.Contains(data.id)) { continue; }
            capables_data.Add(data);
        }
        return capables_data;
    }
    public static CapableData LoadWorldCapableData(string world_id, string item_id)
    {
        if (string.IsNullOrEmpty(world_id)) { return null; }
        WorldSaveData save = SaveEngine.GetWorldSave(world_id);
        if (save == null) { return null; }
        return save.capables.Find(c => c.id == item_id);
    }

    // SAVE LOADED CAPABLE DYNAMIC DATA
    public void SaveLoadedCapablesDynamicData()
    {
        List<Capable> capables = CapableBank.LazyInstance.GetAllLoadedCapables();
        foreach (Capable capable in capables)
        {
            if (capable == null) { continue; }
            capable.SaveInstanceData();
            if (capable.Inventory != null) { capable.Inventory.SaveDynamicInventoryData(); }
        }
        if (log_saving) { Debug.Log($"(CapableSystem) Saved dynamic data for {capables.Count} loaded capables"); }
    }


#if UNITY_EDITOR
    [CustomEditor(typeof(CapableEngine))]
    public class CapableEngineEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            CapableEngine engine = (CapableEngine)target;

            if (GUILayout.Button("Verify Loaded IDs integrity"))
            {
                engine.DebugLoadedIDsIntegrity();
            }
            DrawDefaultInspector();
        }
    }

    private void DebugLoadedIDsIntegrity()
    {
        if (CapableBank.Instance == null || loader == null)
        {
            Debug.LogWarning("(CapableEngine) Could not verify integrity, bank or loader is not loaded. Retry at runtime");
            return;
        }
        // we check that our Loader & Bank has the exact same loaded_capacities key ids
        string debug = "";
        List<string> bank_ids = new List<string>(CapableBank.Instance.GetAllLoadedCapableIDs());
        List<string> loader_ids = new List<string>(loader.LoadedIDs);
        for (int i = bank_ids.Count - 1; i >= 0; i--)
        {
            if (!loader_ids.Contains(bank_ids[i])) { continue; }
            loader_ids.Remove(bank_ids[i]);
            bank_ids.RemoveAt(i);
        }
        int total_diff = bank_ids.Count + loader_ids.Count;
        debug += $"(CapableEngine) Verifying loaded IDs integrity : {total_diff} problems".AddColor(total_diff > 0 ? Color.red : Color.green);
        foreach (string id in bank_ids) { debug += "\n - BANK HAS : " + id; }
        foreach (string id in loader_ids) { debug += "\n - LOADER HAS : " + id; }
        Debug.Log(debug);
    }
#endif

}