using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using UnityEngine;

#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// Stocks the path of prefabs of the capacities
/// can instance them and give them to any capable
/// </summary>

public class CapacityBank : MonoBehaviour
{

    // AWAKE & SINGLETON LOGIC
    public static CapacityBank Instance { get; private set; }
    private void Awake()
    {
        if (Instance == null) { Instance = this; }
        else { Destroy(gameObject); return; }

        // load capacities prefabs
        load_capacities_prefabs();

        // initialize pools
        pooled_capacities = new Dictionary<string,Stack<Capacity>>();
    }


    [Header("Prefabs")]
    // todo for now we can only have 1 single folder for storing the capacities prefabs which is not the best
    // since we have a LOT of capacities (and will have more)
    // , so implement something like this : https://stackoverflow.com/questions/57094126/searching-through-all-subfolders-when-using-resources-load-in-unity
    public string capacities_prefabs_path = "prefabs/capacities/";
    private Dictionary<Type, GameObject> capacities_prefabs = new Dictionary<Type, GameObject>();

    [Header("Logs")]
    public bool log_prefabs_loading = false;
    public bool log_finalizing = false;

    // PREFABS LOADING
    private void load_capacities_prefabs()
    {
        capacities_prefabs = new Dictionary<Type, GameObject>();
        string log_prefabs = "";

        // we load all the prefabs in the prefab path and stock them in the dictionary
        GameObject[] prefabs = Resources.LoadAll<GameObject>(capacities_prefabs_path);
        foreach (GameObject prefab in prefabs)
        {
            Capacity capacity = prefab.GetComponent<Capacity>();
            if (capacity == null) { continue; }

            // we add the go to the prefab dic so we don't have to ever call Resources.Load<>()
            Type capacity_type = capacity.GetType();
            capacities_prefabs.Add(capacity_type, prefab);

            // and add its name to the log
            log_prefabs += "  - " + capacity_type + "\n";
        }

        if (log_prefabs_loading) { Debug.Log($"(CapacityBank) CAPACITIES in the bank - Total {capacities_prefabs.Count} capacities\n\n" +log_prefabs); }
    }



    [Header("Loaded capacities")]
    [SerializeField] protected Dictionary<string, Capacity> loaded_capacities = new Dictionary<string, Capacity>();

    [Header("Sleeping capacities")]
    [SerializeField] protected Transform sleeping_capacities_parent;
    [SerializeField] protected Dictionary<string,Stack<Capacity>> pooled_capacities;

    // low level pool management
    private Capacity extractFromPool(string kind)
    {
        // we look for the given kind of capacity within the pool of pooled capacities
        if (pooled_capacities.ContainsKey(kind) && pooled_capacities[kind] is Stack<Capacity> stack && stack.Count > 0)
        {
            DebugManager.Instance?.GetDebuggable<PoolersDebug>()?.OnCapacityUnslept();
            return stack.Pop();
        }
        return null;
    }
    private void insertInPool(Capacity capa, string kind)
    {
        if (!pooled_capacities.ContainsKey(kind))
        {
            pooled_capacities[kind] = new Stack<Capacity>();
        }
        if (pooled_capacities[kind] is Stack<Capacity> stack)
        {
            stack.Push(capa);
            DebugManager.Instance?.GetDebuggable<PoolersDebug>()?.OnCapacitySlept();
        }
    }


    // LOAD CAPACITIES
    public Capacity Load(CapacityData data , CapableData capable_data)
    {
        // we first try to extract of the right kind from the pool
        Capacity capacity = extractFromPool(data.kind);

        // we successfully extracted from the pooled ones !
        if (capacity == null)
        {
            // if we have no pooled capacity we need to instantiate one

            // we check if we have a corresponding prefab
            Type capa_type = Type.GetType(data.kind);
            if (!capacities_prefabs.ContainsKey(capa_type))
            {
                Debug.LogError("(CapacityBank) No prefab found for capacity kind: " + data.kind); // ! don't hide this log behind something it is IMPORTANT
                capacity = try_to_add_empty_capacity(capa_type);
            }
            else { capacity = Instantiate(capacities_prefabs[capa_type]).GetComponent<Capacity>(); }
            DebugManager.Instance?.GetDebuggable<PoolersDebug>()?.OnCapacityInstantiated();
        }

        // then we can load the data
        capacity.LoadData(data , capable_data );
        capacity.gameObject.SetActive(true);
        loaded_capacities.Add(data.id, capacity);
        return capacity;
    }
    private Capacity try_to_add_empty_capacity(Type capacityType)
    {
        // no capacity prefab found, we try to add an empty capacity instead
        GameObject empty_capacity_prefab = new GameObject();

        // add a capacity to it
        Capacity capacity = (Capacity)empty_capacity_prefab.AddComponent(capacityType);
        return capacity;
    }
    public void FinalizeCapacityLoad(string capa_id, Capable capable)
    {
        Capacity capacity = GetLoadedCapacity(capa_id);
        if (capacity == null) { Debug.LogError($"(CapacityBank) Could not finalize capacity {capa_id} : Capacity not found in loaded dict"); return; }
        FinalizeCapacityLoad(capacity,capable);
    }
    public void FinalizeCapacityLoad(Capacity capa, Capable capable)
    {
        capable.RegisterCapacity(capa);

        // we set the parent & local pos
        capa.transform.SetParent(capable.transform);
        capa.transform.localPosition = capa.data.local_position;

        // and finalize the capacity
        capa.BeReady();
        if (log_finalizing) { Debug.Log($"(CapacityBank) Finalized loading of {capa.ID} !! \n -- was registered in {capable.ID} capacities\n -- and parent set and position set\n -- and capacity.BeReady() was called !"); }
    }

    // UNLOAD CAPACITIES
    public Capacity Unload(CapacityData data)
    {
        // get capacity
        Capacity capacity = GetLoadedCapacity(data.id);
        if (capacity == null) { return null; }
        
        // unload the capacity's data and put it back in the pool
        string kind = capacity.data.kind;
        capacity.UnloadData();
        insertInPool(capacity, kind);

        // remove the capacity from the loaded capacitys list
        loaded_capacities.Remove(data.id);

        // disable the gameObject
        capacity.gameObject.SetActive(false);

        // and set the capacity parent to the sleeping one
        capacity.transform.SetParent(sleeping_capacities_parent);
        return capacity;
    }



    // DESTROY CAPACITIES
    public void DestroyAllCapacitiesInstantly()
    {
        destroy_all_loaded_capacities();
        destroy_all_pooled_capacities();
    }
    private void destroy_all_loaded_capacities()
    {
        foreach (KeyValuePair<string,Capacity> kv in loaded_capacities)
        {
            if (kv.Value == null) { continue; }

            try
            {
                Destroy(kv.Value.gameObject);
                DebugManager.Instance?.GetDebuggable<PoolersDebug>()?.OnUnsleepyCapacityDestroyed();
            }
            catch (MissingReferenceException)
            {
                Debug.LogWarning($"(CapacityBank) Tried to destroy a capacity that was already destroyed, skipping it : {kv.Key}");
            }
        }
        loaded_capacities.Clear();
    }
    private void destroy_all_pooled_capacities()
    {
        // we clear the pool of pooled capables to be sure to destroy all capable gameobjects in the bank
        foreach (KeyValuePair<string, Stack<Capacity>> entry in pooled_capacities)
        {
            Stack<Capacity> stack = entry.Value;
            while (stack.Count > 0)
            {
                Capacity capacity = stack.Pop();
                Destroy(capacity.gameObject);
                DebugManager.Instance?.GetDebuggable<PoolersDebug>()?.OnSleepyCapacityDestroyed();
            }
        }
        pooled_capacities.Clear();
    }




    // CAPA GETTING
    public List<Capacity> GetLoadedCapacities(List<string> ids)
    {
        List<Capacity> capacities = new List<Capacity>();
        foreach (KeyValuePair<string, Capacity> kv in loaded_capacities)
        {
            if (kv.Value == null) { continue; }
            if (ids.Contains(kv.Key)) { capacities.Add(kv.Value); }
        }
        // int diff = ids.Count - capacities.Count
        return capacities;
    }
    public Capacity GetLoadedCapacity(string id)
    {
        if (loaded_capacities.TryGetValue(id, out Capacity capacity)) { return capacity; }
        return null;
    }
    public List<Capacity> GetAllLoadedCapacities() { return loaded_capacities.Values.ToList(); }
    public List<string> GetAllLoadedCapacitiesIDs() { return loaded_capacities.Keys.ToList(); }


#if UNITY_EDITOR
    [CustomEditor(typeof(CapacityBank))]
    public class CapacityBankEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            CapacityBank bank = (CapacityBank)target;

            if (GUILayout.Button("Debug Bank Details"))
            {
                bank.DebugBankDetails();
            }
            DrawDefaultInspector();
        }
    }
#endif

    public string DebugBankDetails()
    {
        if (pooled_capacities == null) { Debug.LogWarning("(CapacityBank) OMG try this at runtime you fool !"); return ""; }

        string debug = "";
        Dictionary<string, (int, int, int, int)> pools_stats = new Dictionary<string, (int, int, int, int)>();
        int total_pooled = 0;
        int total_problems = 0;
        foreach (string key in pooled_capacities.Keys)
        {
            pools_stats[key] = GetPooledCapacityStatsOfStack(key);
            total_pooled += pools_stats[key].Item1;
        }
        debug += "POOLED CAPACITIES : " + total_pooled;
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

        debug += "\n\nLOADED CAPACITIES : " + loaded_capacities.Count;
        foreach (var kvp in loaded_capacities)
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
        }
        string final_debug = $"(CapacityBank) POOLER DETAILS : {total_problems} problems\n\n".AddColor(total_problems > 0 ? Color.red : Color.green) + debug + "\n\n";
        Debug.Log(final_debug);
        return final_debug;
    }
    private (int, int, int, int) GetPooledCapacityStatsOfStack(string stack)
    {
        // [SerializeField] protected Dictionary<string, Stack<Capacity>> pooled_capacities;
        Stack<Capacity> capas;
        if (!pooled_capacities.TryGetValue(stack, out capas)) { Debug.LogError($"(CapacityBank) Has no pooled stack of capacities with type {stack}"); return (0, 0, 0, 0); }
        int count = 0, loaded = 0, ready = 0, nulls = 0;
        foreach (Capacity cap in capas)
        {
            count++;
            if (cap == null) { nulls++; continue; }
            if (cap.Loaded) { loaded++; }
            if (cap.Ready) { ready++; }
        }
        return (count, loaded, ready, nulls);
    }

}