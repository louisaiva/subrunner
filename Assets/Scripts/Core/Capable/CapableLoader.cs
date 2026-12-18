using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;


[Serializable] public class CapableLoader : Loader
{

    [Header("Capable Loader specific logs")]
    public bool log_visibility = false;
    public bool log_data = false;

    [Header("Hiding the already did error")]
    public bool hide_already_did = false;

    [Header("Loaded Capables data")]
    public Dictionary<string, CapableData> loaded_capables_data = new Dictionary<string, CapableData>();


    // MAIN ENTRY POINTS
    public CapableLoadTask AskLoadCapable(string id, bool asap=false) => AskLoad<CapableLoadTask>(new string[1] {id}, asap:asap).FirstOrDefault();
    public List<CapableLoadTask> AskLoadCapables(List<string> ids, TaskCallbacks callbacks = null) => AskLoad<CapableLoadTask>(ids.ToArray(), cb: callbacks);
    public CapableUnloadTask AskUnloadCapable(string id, bool asap = false) => AskUnload<CapableUnloadTask>(new string[1] {id}, asap: asap).FirstOrDefault();
    public List<CapableUnloadTask> AskUnloadCapables(List<string> ids) => AskUnload<CapableUnloadTask>(ids.ToArray());

    // CAPABLE LOADING / UNLOADING
    protected override bool Load(string id, ref List<LoadTask> sub_capacities_tasks)
    {
        // we get the chunk data
        CapableData data = CapableEngine.Instance.GetCapableDataFromID(id);
        if (data == null)
        {
            Debug.LogError("(CapableLoader) Can't load capable, Capable data not found for id: " + id);
            return false;
        }

        // we load the capable from the data
        if (log_data) { Debug.Log($"(CapableLoader) Loading capable '{data.id}' \n{data.GetDetails()}"); }
        Capable capable = CapableBank.Instance.Load(data, ref sub_capacities_tasks);
        if (capable == null)
        {
            if (!hide_already_did) { Debug.LogError("(CapableLoader) Bank could not load " + data.id + " :/ probably another capable with same ID exists already"); }
            return false;
        }
        loaded_capables_data.Add(data.id, data);
        loaded_this_frame.Add(capable);

        hide_show_capable_on_load(capable, data);
        return true;
    }
    protected override bool Unload(string id, ref List<LoadTask> sub_capacities_tasks)
    {
        if (!loaded_capables_data.ContainsKey(id))
        {
            Debug.LogWarning($"(CapableLoader - Unload) Capable {id} is not loaded (or inexistant)");
            return true;
        }

        CapableData data = loaded_capables_data[id];
        if (log_data) { Debug.Log($"(CapableLoader) Unloading capable '{data.id}' \n{data.GetDetails()}"); }
        Capable capable = CapableBank.Instance.Unload(data, ref sub_capacities_tasks);
        if (capable == null)
        {
            Debug.LogError($"(CapableLoader - Unload) Capable {id} was supposed to get unloaded this frame but it is null ?");
            return false;
        }

        // no need to check door engine
        loaded_capables_data.Remove(id);
        return true;
    }

    // CAPABLE FINALIZING LOADING when task is successful
    protected override void OnTaskSuccess(LoadTask gen_task)
    {
        if (gen_task is CapableLoadTask task) { CapableBank.Instance.FinalizeCapableLoad(task.ID); }
        else if (gen_task is CapableUnloadTask untask)
        {
            Capable capable = CapableBank.Instance.FinalizeCapableUnload(untask.ID);
            if (capable == null)
            {
                if (!hide_already_did) { Debug.LogError($"(CapableLoader - OnTaskSuccess[Unload]) Capable {untask.ID} was supposed to finalize unloading this frame but it is null ?"); }
                return;
            }
            unloaded_this_frame.Add(capable);
        }
    }



    // LOW LEVEL LOADING FLOW
    private List<Capable> loaded_this_frame = new List<Capable>();
    private List<Capable> unloaded_this_frame = new List<Capable>();
    protected override void BeforeRunTask()
    {
        loaded_this_frame.Clear();
        unloaded_this_frame.Clear();
    }
    protected override void AfterRunTask()
    {
        // world log for the loaded entities
        if (loaded_this_frame.Count > 0)
        {
            string details = $"(CapableEngine) Loaded {loaded_this_frame.Count} Capable this frame :\n";
            foreach (Capable cap in loaded_this_frame) { details += "  " + (cap == null ? "null" : cap.ID) + "\n"; }
            WorldLogger.Log(details);
        }

        if (unloaded_this_frame.Count == 0) { return; }

        // we world log
        if (unloaded_this_frame.Count > 0)
        {
            string details = $"(CapableEngine) Unloaded {unloaded_this_frame.Count} Capable this frame :\n";
            foreach (Capable cap in unloaded_this_frame) { details += "  " + (cap == null ? "null" : cap.ID) + "\n"; }
            WorldLogger.Log(details);
        }

        // we call MovableEngine.UnregisterInBatch to remove all the capable we just disabled
        List<Movable> unloaded_movables = unloaded_this_frame/* .Where(c => c != null) */.OfType<Movable>().ToList();
        if (log_visibility && unloaded_movables.Count > 0) { Debug.Log($"(CapableLoader - AfterRunTask) Calling MovableEngine.UnregisterInBatch for {unloaded_movables.Count} entities : \n  - {(string.Join("\n  - ", unloaded_movables))}"); }
        MovableEngine.Instance.UnregisterInBatch(unloaded_movables);
    }

    /// <summary>
    /// this helper low level method is called when we load a capable,
    /// it checks if the capable's room is visible or not, and hide/show the capable accordingly.
    /// if the capable is a door it makes it visible if at least one of the 2 rooms is visible
    /// </summary>
    /// <param name="capable"></param>
    /// <param name="data"></param>
    private void hide_show_capable_on_load(Capable capable, CapableData data)
    {
        // check game state, if we are in GameState.Building then we always show
        if (GameManager.State == GameState.Building)
        {
            capable.AnimPlayer.Show();
            if (log_visibility) { Debug.Log($"(CapableSystem - Load) Game state is {"Building".AddColor(Color.greenYellow)} --> " + " SHOWING CAPABLE ".AddColor(Color.cyan) + data.id); }
            return;
        }
        if (capable.AnimPlayer == null)
        {
            if (log_visibility) { Debug.LogWarning($"(CapableSystem - Load) Capable {data.id} has no AnimPlayer --> " + " CANT SHOW / HIDE ".AddColor(Color.red)); }
            return;
        }

        // ChunkData chunk;
        if (data is DoorData ddata)
        {
            // we get the 2 rooms of the door
            // chunk = ChunkEngine.Instance.GetChunkDataFromID(ddata.room1_id);
            if (RoomEngine.DoorEngine.IsRoomVisible(ddata.room1_id))
            {
                capable.AnimPlayer.Show();
                if (log_visibility) { Debug.Log($"(CapableSystem - Load) Door {data.id} ({ddata.room1_id} - {ddata.room2_id}) has {"room1 visible".AddColor(Color.greenYellow)} --> " + "SHOWING DOOR".AddColor(Color.cyan)); }
                return;
            }
            // chunk = ChunkEngine.Instance.GetChunkDataFromID(ddata.room2_id);
            if (RoomEngine.DoorEngine.IsRoomVisible(ddata.room2_id))
            {
                capable.AnimPlayer.Show();
                if (log_visibility) { Debug.Log($"(CapableSystem - Load) Door {data.id} ({ddata.room1_id} - {ddata.room2_id}) has {"room2 visible".AddColor(Color.greenYellow)} --> " + "SHOWING DOOR".AddColor(Color.cyan)); }
                return;
            }

            // else both rooms are not visible, we hide the door
            capable.AnimPlayer.Hide();
            if (log_visibility) { Debug.Log($"(CapableSystem - Load) Door {data.id} ({ddata.room1_id} - {ddata.room2_id}) has {"BOTH rooms NOT visible".AddColor(Color.yellow)} --> " + "HIDING DOOR".AddColor(Color.magenta)); }
            return;
        }


        // else the capable is not a door.


        // RoomData room = ;
        string room_on_load = data.room;
        if (string.IsNullOrEmpty(room_on_load))
        {
            if (log_visibility) { Debug.LogWarning($"(CapableSystem - Load) Capable {data.id} has a {"null room on load".AddColor(Color.red)} --> " + "HIDING CAPABLE".AddColor(Color.magenta)); }
            return;
        }
        if (room_on_load == "item_was_just_dropped")
        {
            if (log_visibility) { Debug.LogWarning($"(CapableSystem - Load) Item {data.id} {"was just dropped".AddColor(Color.yellow)} --> " + "HIDING CAPABLE".AddColor(Color.magenta) + " (for now, will be shown as soon as it gets a chunk)"); }
            return;
        }

        if (!RoomEngine.DoorEngine.IsRoomVisible(room_on_load))
        {
            capable.AnimPlayer.Hide();
            if (log_visibility) { Debug.Log($"(CapableSystem - Load) Capable {data.id} is in room {room_on_load} which {"IS NOT".AddColor(Color.yellow)} visible --> " + "HIDING CAPABLE".AddColor(Color.magenta)); }
            return;
        }

        capable.AnimPlayer.Show();
        if (log_visibility) { Debug.Log($"(CapableSystem - Load) Capable {data.id} is in room {room_on_load} which {"IS".AddColor(Color.greenYellow)} visible --> " + "SHOWING CAPABLE".AddColor(Color.cyan)); }
    }



    // CLEAR
    public override void Clear()
    {
        base.Clear();
        loaded_capables_data.Clear();
    }



}

[Serializable] public class CapableLoadTask : Loader.LoadTask
{
    public CapableLoadTask() : base() { type = TaskType.Load; }
    public override bool LoadedTheIDWithSuccess(string id, Loader loader)
    {
        if (loader is not CapableLoader cloader) { return false; }
        return Load(id, cloader);
    }

    public async Task<Capable> AwaitCapableLoad()
    {
        while (!IsDone) { await Task.Yield(); }
        return CapableBank.Instance.GetLoadedCapable(ID);
    }

}
[Serializable] public class CapableUnloadTask : Loader.LoadTask
{
    public CapableUnloadTask() : base() { type = TaskType.Unload; }
    public override bool UnloadedTheIDWithSuccess(string id, Loader loader)
    {
        if (loader is not CapableLoader cloader) { return false; }
        return Unload(id, cloader);
    }
}