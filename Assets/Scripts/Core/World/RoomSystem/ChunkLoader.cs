using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;


[Serializable] public class ChunkLoader : Loader
{
    // private HashSet<ChunkData> loaded_chunks = new HashSet<ChunkData>(); // all the chunks that are currently loaded
    // private HashSet<string> loaded_chunks_ids = new HashSet<string>();
    // public string[] LoadedChunkIDs { get => loaded_ids.ToArray(); }

    // private HashSet<string> chunks_waiting_for_load = new HashSet<string>(); // only real ones that need loading
    // private HashSet<string> chunks_waiting_for_unload = new HashSet<string>(); // only those that need unloading
    // [SerializeField] private List<ChunkLoadTask> load_tasks = new List<ChunkLoadTask>();
    // [SerializeField] private List<ChunkUnloadTask> unload_tasks = new List<ChunkUnloadTask>();

    // LOGS
    // [Header("Logs")]
    // [SerializeField] private bool log_ask = false;


    // MAIN ENTRY POINTS
    public List<ChunkLoadTask> AskLoadChunks(string[] chunks_ids) => AskLoad<ChunkLoadTask>(chunks_ids);
    /* {
        if (chunks_ids.Length == 0) { return null; }
        ChunkLoadTask task = new ChunkLoadTask(chunks_ids);
        load_tasks.Add(task);

        if (log_ask) { Debug.Log("(ChunkLoader) Asked to load chunks: " + string.Join(", ", chunks_ids)); }

        // remove the chunks that are waiting for unload and add the ones that are not already waiting for load
        foreach (string chunk_id in chunks_ids)
        {
            chunks_waiting_for_unload.Remove(chunk_id);
            chunks_waiting_for_load.Add(chunk_id);
        }

        return task; 
    }*/
    public List<ChunkUnloadTask> AskUnloadChunks(string[] chunks_ids) => AskUnload<ChunkUnloadTask>(chunks_ids);
    /*{
         if (chunks_ids.Length == 0) { return null; }
        ChunkUnloadTask task = new ChunkUnloadTask(chunks_ids);
        unload_tasks.Add(task);

        if (log_ask) { Debug.Log("(ChunkLoader) Asked to unload chunks: " + string.Join(", ", chunks_ids)); }

        // remove the chunks that are waiting for load and add the ones that are not already waiting for unload
        foreach (string chunk_id in chunks_ids)
        {
            chunks_waiting_for_load.Remove(chunk_id);
            chunks_waiting_for_unload.Add(chunk_id);
        }

        return task; 
    }*/


    // TASKS RUNNING
    /* public void RunTask()
    {
        if (log_run) { Debug.Log("(ChunkLoader) Running tasks. (" + load_tasks.Count + " loading, " + unload_tasks.Count + " unloading)"); }

        // we do ONE loading task & ONE unloading task
        ChunkLoadTask load_task = get_first_waiting_loading_task();
        if (load_task != null) { load_task.Run(this); }

        ChunkUnloadTask unload_task = get_first_waiting_unloading_task();
        if (unload_task != null) { unload_task.Run(this); }

        // we remove the done tasks
        for (int i = load_tasks.Count - 1; i >= 0; i--)
        {
            load_tasks[i].UpdateState();
            if (load_tasks[i].IsDone) { load_tasks.RemoveAt(i); }
        }
        for (int i = unload_tasks.Count - 1; i >= 0; i--)
        {
            unload_tasks[i].UpdateState();
            if (unload_tasks[i].IsDone) { unload_tasks.RemoveAt(i); }
        }

        // load_tasks.RemoveAll(t => t.IsDone);
        // unload_tasks.RemoveAll(t => t.IsDone);
    }
    private ChunkLoadTask get_first_waiting_loading_task()
    {
        for (int i = 0; i < load_tasks.Count; i++)
        {
            if (load_tasks[i].State == TaskState.Waiting) { return (ChunkLoadTask) load_tasks[i]; }
        }
        return null;
    }
    private ChunkUnloadTask get_first_waiting_unloading_task()
    {
        for (int i = 0; i < unload_tasks.Count; i++)
        {
            if (unload_tasks[i].State == TaskState.Waiting) { return (ChunkUnloadTask) unload_tasks[i]; }
        }
        return null;
    } */


    // CHUNK LOADING / UNLOADING
    protected override bool Load(string chunk_id /*, out CapableLoadTask task*/) // for later
    {
        if (base.Load(chunk_id)) { return true; } // ! always need to be first thing, checks if it is already loaded

        // we get the chunk data
        ChunkData data = ChunkEngine.Instance.GetChunkDataFromID(chunk_id);
        if (data == null) { return false; }

        // load the chunk from bank
        ChunkBank.Instance.Load(data);
        waiting_for_load.Remove(chunk_id);
        loaded_ids.Add(chunk_id);
        if (log_loading) { Debug.Log("(ChunkLoader) Loaded " + chunk_id); }

        // hide the room (and so the just loaded chunk's capables) if the room is not visible, otherwise show it
        if (!RoomEngine.DoorEngine.IsRoomVisible(data.room_id)) { RoomEngine.DoorEngine.HideRoom(data.room_id); }
        else { RoomEngine.DoorEngine.ShowRoom(data.room_id); }
        return true;
    }
    protected override bool Unload(string chunk_id /*, out CapableUnloadTask task*/) // for later
    {
        if (base.Unload(chunk_id)) { return true; }  // ! always need to be first thing checks if it is already unloaded

        // we get the chunk data
        ChunkData data = ChunkEngine.Instance.GetChunkDataFromID(chunk_id);
        if (data == null) { return false; }

        // unload the chunk from bank
        ChunkBank.Instance.Unload(data);
        waiting_for_unload.Remove(chunk_id);
        loaded_ids.Remove(chunk_id);
        if (log_loading) { Debug.Log("(ChunkLoader) Unloaded " + chunk_id); }

        // no need to check door engine
        return true;
    }



    // GETTERS
    // public bool IsChunkLoaded(ChunkData data) { return loaded_chunks.Contains(data); }
    // public bool IsChunkLoaded(string chunk_id) { return loaded_ids.Contains(chunk_id); }
    // public bool WillChunkBeLoaded(string chunk_id) { return chunks_waiting_for_load.Contains(chunk_id) || (loaded_ids.Contains(chunk_id) && !chunks_waiting_for_unload.Contains(chunk_id)); }
    // public bool WillChunkBeUnloaded(string chunk_id) { return chunks_waiting_for_unload.Contains(chunk_id) || (!loaded_ids.Contains(chunk_id) && !chunks_waiting_for_load.Contains(chunk_id)); }
    // public bool is_chunk_waiting_for_load(string chunk_id) { return chunks_waiting_for_load.Contains(chunk_id); }
    // public bool is_chunk_waiting_for_unload(string chunk_id) { return chunks_waiting_for_unload.Contains(chunk_id); }


    // CLEAR
    /* public override void Clear()
    {
        // loaded_chunks.Clear();
        // loaded_ids.Clear();
        base.Clear();
        // chunks_waiting_for_load.Clear();
        // chunks_waiting_for_unload.Clear();
        
    } */
}

[Serializable] public class ChunkLoadTask : Loader.LoadTask
{
    public ChunkLoadTask() : base() { type = TaskType.Load; }
    public override bool LoadedTheIDWithSuccess(string id, Loader loader)
    {
        if (loader is not ChunkLoader cloader) { return false; }
        // if (!cloader.is_waiting_for_load(id)) { return true; } // no need to load it after all, maybe it went back to unload waiting // ! update : this is not necessary because now we properly Cancel() the obsolete tasks on Asking new ones
        if (!Load(id, cloader)) { return false; }
        return true;
    }
}
[Serializable] public class ChunkUnloadTask : Loader.LoadTask
{
    public ChunkUnloadTask() : base() { type = TaskType.Unload; }
    public override bool UnloadedTheIDWithSuccess(string id, Loader loader)
    {
        if (loader is not ChunkLoader cloader) { return false; }
        // if (!cloader.is_waiting_for_unload(id)) { return true; } // no need to unload it after all, maybe it went back to load waiting // ! update : this is not necessary because now we properly Cancel() the obsolete tasks on Asking new ones
        if (!Unload(id, cloader)) { return false; }
        return true;
    }
}