using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

[Serializable] public class CapacityLoader : Loader
{

    [Header("Capacity Loader specific logs")]
    public bool log_data = false;

    [Header("Loaded Capacities data")]
    public Dictionary<string, CapacityData> loaded_capacities_data = new Dictionary<string, CapacityData>();


    // ASYNC MAIN ENTRY POINTS
    public CapacityLoadTask AskLoadCapacity(string id, bool asap = false, TaskCallbacks callbacks = null) => AskLoad<CapacityLoadTask>(new string[1] { id }, asap: asap, cb:callbacks).FirstOrDefault();
    public CapacityUnloadTask AskUnloadCapacity(string id, bool asap = false) => AskUnload<CapacityUnloadTask>(new string[1] { id }, asap: asap).FirstOrDefault();
    public List<CapacityLoadTask> AskLoadCapacities(List<string> ids, bool asap = false, TaskCallbacks callbacks = null) => AskLoad<CapacityLoadTask>(ids.ToArray(), asap: asap, cb: callbacks);
    public List<CapacityUnloadTask> AskUnloadCapacities(List<string> ids) => AskUnload<CapacityUnloadTask>(ids.ToArray());


    // SYNC ENTRY POINTS
    // todo : PLEASE NEVER CALL THESE 4 FOLLOWING METHODS AGAIN - Use the good other async task method above
    /* public Capacity LoadCapacityImmediately(string id, Capable capable)
    {
        if (TryGetActiveLoadTask(id, out LoadTask load_task)) { load_task.Cancel(); }
        if (TryGetActiveUnloadTask(id, out LoadTask unload_task)) { unload_task.Cancel(); }
        Capacity capacity = CapacityBank.Instance.GetLoadedCapacity(id);
        if (capacity != null)
        {
            if (log_loading) { Debug.Log("(CapacityLoader - LoadImmediately) Already loaded " + id); }
            return capacity;
        }

        capacity = load_immediately(id, capable);
        if (capacity == null) { Debug.LogError($"(CapacityLoader) Could not load capacity {id} immediately :///"); return null; }

        // and we finally load it
        if (log_loading) { Debug.Log("(CapacityLoader) Loaded immediately " + id); }
        return capacity;
    }
    private Capacity load_immediately(string id, Capable capable)
    {
        List<LoadTask> sct = new List<LoadTask>();
        if (!load(id, ref sct)) { return null; }
        foreach (LoadTask task in sct) { task.Cancel(); }
        Capacity capa = CapacityBank.Instance.GetLoadedCapacity(id);
        if (capa == null) { return null; }

        // we register the capacity into the capable
        capable.RegisterCapacity(capa);

        // we set the parent & local pos
        capa.transform.SetParent(capable.transform);
        capa.transform.localPosition = capa.data.local_position;
        capa.BeReady();
        return capa;
    }
    public Capacity UnloadCapacityImmediately(string id, Capable capable)
    {
        if (TryGetActiveLoadTask(id, out LoadTask load_task)) { load_task.Cancel(); }
        if (TryGetActiveUnloadTask(id, out LoadTask unload_task)) { unload_task.Cancel(); }
        Capacity capacity = CapacityBank.Instance.GetLoadedCapacity(id);
        if (capacity == null)
        {
            if (log_loading) { Debug.Log("(CapacityLoader - UnloadImmediately) Already unloaded " + id); }
            return null;
        }

        capacity = unload_immediately(capacity, capable);
        if (capacity == null) { Debug.LogError($"(CapacityLoader) Could not unload capacity {id} immediately :///"); return null; }

        // and we finally load it
        if (log_loading) { Debug.Log("(CapacityLoader) Unloaded immediately " + id); }
        return capacity;
    }
    private Capacity unload_immediately(Capacity capacity, Capable capable)
    {
        string id = capacity.ID;
        List<LoadTask> sct = new List<LoadTask>();
        if (!unload(id, ref sct)) { return null; }
        foreach (LoadTask task in sct) { task.Cancel(); }

        // we unregister the capacity in the capable
        capable.UnregisterCapacity(capacity);
        return capacity;
    } */


    // LOADING / UNLOADING
    protected override bool Load(string id, ref List<LoadTask> _)
    {
        // getting data
        CapacityData data = CapacityEngine.Instance.GetCapacityDataFromID(id);
        if (data == null)
        {
            Debug.LogError("(CapacityLoader) Can't load capacity, Capacity data not found for id: " + id);
            return false;
        }

        // loading capa from data
        if (log_data) { Debug.Log($"(CapacityLoader) Loading capacity '{data.id}' \n{data.GetDetails()}"); }
        Capacity capacity = CapacityBank.Instance.Load(data, null);
        if (capacity == null)
        {
            Debug.LogError("(CapacityLoader) Bank could not load " + data.id + " :/ probably another capacity with same ID exists already");
            return false;
        }

        // success ! :D
        loaded_capacities_data.Add(data.id, data);
        return true;
    }
    protected override bool Unload(string id, ref List<LoadTask> _)
    {
        if (!loaded_capacities_data.ContainsKey(id))
        {
            Debug.LogError("(CapacityLoader) Can't unload capacity, Capacity data not found for id: " + id);
            return false;
        }
        CapacityData data = loaded_capacities_data[id];

        // we found the data, we unload it
        if (log_data) { Debug.Log($"(CapacityLoader) Unloading capacity '{data.id}' \n{data.GetDetails()}"); }
        Capacity capacity = CapacityBank.Instance.Unload(data);
        if (capacity == null)
        {
            Debug.LogError("(CapacityLoader) Bank could not unload " + data.id + ". it was supposed to get unloaded this frame but it is null ?");
            return false;
        }

        loaded_capacities_data.Remove(id);
        if (log_loading) { Debug.Log("(CapacityLoader) Unloaded " + id); }
        return true;
    }


    protected override void BeforeRunTask() {}
    protected override void AfterRunTask() {}


    // CLEAR
    public override void Clear()
    {
        base.Clear();
        loaded_capacities_data.Clear();
    }



}

[Serializable] public class CapacityLoadTask : Loader.LoadTask
{
    public CapacityLoadTask() : base() { type = TaskType.Load; }
    public override bool LoadedTheIDWithSuccess(string id, Loader loader)
    {
        if (loader is not CapacityLoader cloader) { return false; }
        return Load(id, cloader);
    }
}
[Serializable] public class CapacityUnloadTask : Loader.LoadTask
{
    public CapacityUnloadTask() : base() { type = TaskType.Unload; }
    public override bool UnloadedTheIDWithSuccess(string id, Loader loader)
    {
        if (loader is not CapacityLoader cloader) { return false; }
        return Unload(id, cloader);
    }
}