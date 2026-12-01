using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

[Serializable] public class CapacityLoader : Loader
{

    public bool log_loading_extended = false;

    [Header("Loaded Capacities data")]
    public Dictionary<string, CapacityData> loaded_capacities_data = new Dictionary<string, CapacityData>();


    // MAIN ENTRY POINTS
    public CapacityLoadTask AskLoadCapacity(string id, bool asap = false) => AskLoad<CapacityLoadTask>(new string[1] { id }, asap: asap).FirstOrDefault();
    public CapacityUnloadTask AskUnloadCapacity(string id, bool asap = false) => AskUnload<CapacityUnloadTask>(new string[1] { id }, asap: asap).FirstOrDefault();
    public List<CapacityLoadTask> AskLoadCapacities(List<string> ids) => AskLoad<CapacityLoadTask>(ids.ToArray());
    public List<CapacityUnloadTask> AskUnloadCapacities(List<string> ids) => AskUnload<CapacityUnloadTask>(ids.ToArray());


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
        if (log_loading_extended) { Debug.Log($"(CapacityEngine - Load) Loading capacity '{data.id}' \n{data.GetDetails()}"); }
        Capacity capacity = CapacityBank.Instance.Load(data, null);
        if (capacity == null)
        {
            Debug.LogError("(CapacityLoader) Bank could not load " + data.id + " :/ probably another capacity with same ID exists already");
            return false;
        }

        // success ! :D
        loaded_capacities_data.Add(data.id, data);
        if (log_loading) { Debug.Log("(CapacityEngine) Loaded " + data.id); }
        return true;
    }
    protected override bool Unload(string id, ref List<LoadTask> _)
    {
        /* if (!loaded_capables_data.ContainsKey(id))
        {
            Debug.LogWarning($"(CapacityLoader - Unload) Capable {id} is not loaded (or inexistant)");
            return true;
        }

        CapableData data = loaded_capables_data[id];
        Capable capable = CapableBank.Instance.Unload(data); */
        // if (capable == null) { Debug.LogError($"(CapacityLoader - Unload) Capable {id} was supposed to get unloaded this frame but it is null ?"); }

        // no need to check door engine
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
        if (!Load(id, cloader)) { return false; }
        return true;
    }
}
[Serializable] public class CapacityUnloadTask : Loader.LoadTask
{
    public CapacityUnloadTask() : base() { type = TaskType.Unload; }
    public override bool UnloadedTheIDWithSuccess(string id, Loader loader)
    {
        if (loader is not CapacityLoader cloader) { return false; }
        if (!Unload(id, cloader)) { return false; }
        return true;
    }
}