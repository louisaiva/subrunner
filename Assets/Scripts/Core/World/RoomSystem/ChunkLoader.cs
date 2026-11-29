using System;
using System.Collections.Generic;


[Serializable] public class ChunkLoader : Loader
{

    // MAIN ENTRY POINTS
    public List<ChunkLoadTask> AskLoadChunks(string[] chunks_ids) => AskLoad<ChunkLoadTask>(chunks_ids);
    public List<ChunkUnloadTask> AskUnloadChunks(string[] chunks_ids) => AskUnload<ChunkUnloadTask>(chunks_ids);


    // CHUNK LOADING / UNLOADING
    protected override bool Load(string chunk_id, ref List<LoadTask> sub_capable_tasks) // for later
    {
        // we get the chunk data
        ChunkData data = ChunkEngine.Instance.GetChunkDataFromID(chunk_id);
        if (data == null) { return false; }

        // load the chunk from bank
        ChunkBank.Instance.Load(data, ref sub_capable_tasks);

        // hide the room (and so the just loaded chunk's capables) if the room is not visible, otherwise show it
        if (!RoomEngine.DoorEngine.IsRoomVisible(data.room_id)) { RoomEngine.DoorEngine.HideRoom(data.room_id); }
        else { RoomEngine.DoorEngine.ShowRoom(data.room_id); }
        return true;
    }
    protected override bool Unload(string chunk_id /*, ref List<UnloadTask> sub_capable_tasks*/) // for later
    {
        // we get the chunk data
        ChunkData data = ChunkEngine.Instance.GetChunkDataFromID(chunk_id);
        if (data == null) { return false; }

        // unload the chunk from bank
        ChunkBank.Instance.Unload(data);

        // no need to check door engine
        return true;
    }
}

[Serializable] public class ChunkLoadTask : Loader.LoadTask
{
    public ChunkLoadTask() : base() { type = TaskType.Load; }
    public override bool LoadedTheIDWithSuccess(string id, Loader loader, ref List<Loader.LoadTask> sub_tasks)
    {
        if (loader is not ChunkLoader cloader) { return false; }
        if (!Load(id, cloader, ref sub_tasks)) { return false; }
        return true;
    }
}
[Serializable] public class ChunkUnloadTask : Loader.LoadTask
{
    public ChunkUnloadTask() : base() { type = TaskType.Unload; }
    public override bool UnloadedTheIDWithSuccess(string id, Loader loader)
    {
        if (loader is not ChunkLoader cloader) { return false; }
        if (!Unload(id, cloader)) { return false; }
        return true;
    }
}