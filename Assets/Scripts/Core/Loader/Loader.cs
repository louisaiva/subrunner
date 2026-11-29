using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;


[Serializable] public abstract class Loader
{

    [Header("Load Parameters")]
    [Range(1,50), SerializeField] private int load_task_per_run = 1;
    [Range(1,50), SerializeField] private int unload_task_per_run = 1;

    private HashSet<string> waiting_for_load = new HashSet<string>(); // only real ones that need loading
    private HashSet<string> waiting_for_unload = new HashSet<string>(); // only those that need unloading
    [SerializeReference] protected List<LoadTask> load_tasks = new List<LoadTask>();
    [SerializeReference] protected List<LoadTask> unload_tasks = new List<LoadTask>();
    private HashSet<string> loaded_ids = new HashSet<string>();
    public string[] LoadedIDs { get => loaded_ids.ToArray(); }
    public List<string> WillLoadedIDs
    {
        get
        {
            List<string> ids = new List<string>(loaded_ids);
            foreach (string id in waiting_for_load)
            {
                if (ids.Contains(id)) { continue; }
                ids.Add(id);
            }
            return ids;
        }
    }

    // LOGS
    [Header("Logs")]
    [SerializeField] private bool log_ask = false;
    [SerializeField] private bool log_ask_extended = false;
    [SerializeField] protected bool log_run = false;
    [SerializeField] protected bool log_loading = false;

    // CLEAR
    public virtual void Clear()
    {
        loaded_ids.Clear();
        waiting_for_load.Clear();
        waiting_for_unload.Clear();
        foreach (LoadTask task in load_tasks.Concat(unload_tasks))
        {
            task.OnCanceled -= OnTaskCanceled;
            task.OnFailed -= OnTaskFailed;
            task.Cancel();
            task.Clear();
        }
        load_tasks.Clear();
        unload_tasks.Clear();
    }

    // ASK LOAD & ASK UNLOAD
    protected virtual List<T> AskLoad<T>(string[] ids) where T : LoadTask, new()
    {
        if (ids.Length == 0) { return null; }
        List<T> new_loads = new List<T>();
        if (log_ask) { Debug.Log($"({this.GetType().Name}) Asked to load : " + string.Join(", ", ids) + " | " + GetTasksDetails()); }

        // remove the id that are waiting for unload and add the ones that are not already waiting for load
        foreach (string id in ids)
        {
            if (TryGetActiveUnloadTask(id, out LoadTask unload_task)) /* { Debug.LogError($"({this.GetType().Name}) We successfully removed {id} from waiting_for_unload list when asking to load it, BUT could not found the corresponding UnloadTask to Cancel it : {GetTasksDetails()}"); } */
            {
                unload_task.Cancel();
                if (log_ask_extended) { Debug.Log($"({this.GetType().Name}) canceled existing unload_task for {id}"); }
            }

            if (!waiting_for_load.Add(id))
            {
                if (TryGetActiveLoadTask(id, out LoadTask existing_load_task))
                {
                    // we already have a loading_task for this exact id. no need to recreate it, we simply pass it.
                    if (existing_load_task is not T existing_T) { Debug.LogError($"({this.GetType().Name}) We found existing task for {id} but it is of type {existing_load_task.GetType().Name} instead of being of the requested type {typeof(T).Name} "); continue; }
                    new_loads.Add(existing_T);
                    if (log_ask_extended) { Debug.Log($"({this.GetType().Name}) returned existing load_task for {id}"); }
                    continue;
                }
                Debug.LogError($"({this.GetType().Name}) We could not add {id} to waiting_for_load, which means {id} is already present inside. BUT could not found any corresponding waiting LoadTask to return it : {GetTasksDetails()}");
            }

            // we have no existing task for this id. we need to create it
            T load_task = new T();
            load_task.SetID(id);
            load_tasks.Add(load_task);
            new_loads.Add(load_task);
            load_task.OnCanceled += OnTaskCanceled;
            load_task.OnFailed += OnTaskFailed;
            if (log_ask_extended) { Debug.Log($"({this.GetType().Name}) created load_task for {id}"); }
        }

        return new_loads;
    }
    protected virtual List<T> AskUnload<T>(string[] ids) where T : LoadTask, new()
    {
        if (ids.Length == 0) { return null; }
        List<T> new_unloads = new List<T>();
        if (log_ask) { Debug.Log($"({this.GetType().Name}) Asked to unload : " + string.Join(", ", ids)); }

        // remove the id that are waiting for unload and add the ones that are not already waiting for load
        foreach (string id in ids)
        {
            if (TryGetActiveLoadTask(id, out LoadTask load_task)) /* { Debug.LogError($"({this.GetType().Name}) We successfully removed {id} from waiting_for_load list when asking to unload it, BUT could not found the corresponding LoadTask to Cancel it : {GetTasksDetails()}"); } */
            {
                load_task.Cancel();
                if (log_ask_extended) { Debug.Log($"({this.GetType().Name}) canceled existing load_task for {id}"); }
            }

            if (!waiting_for_unload.Add(id))
            {
                if (TryGetActiveUnloadTask(id, out LoadTask existing_unload_task))
                {
                    // we already have a unloading_task for this exact id. no need to recreate it, we simply pass it.
                    if (existing_unload_task is not T existing_T) { Debug.LogError($"({this.GetType().Name}) We found existing task for unloading {id} but it is of type {existing_unload_task.GetType().Name} instead of being of the requested type {typeof(T).Name} "); continue; }
                    new_unloads.Add(existing_T);
                    if (log_ask_extended) { Debug.Log($"({this.GetType().Name}) returned existing unload_task for {id}"); }
                    continue;
                }
                Debug.LogError($"({this.GetType().Name}) We could not add {id} to waiting_for_unload, which means {id} is already present inside. BUT could not found any corresponding waiting UnloadTask to return it : {GetTasksDetails()}");
            }

            // we have no existing task for this id. we need to create it
            T unload_task = new T();
            unload_task.SetID(id);
            unload_tasks.Add(unload_task);
            new_unloads.Add(unload_task);
            unload_task.OnCanceled += OnTaskCanceled;
            unload_task.OnFailed += OnTaskFailed;
            if (log_ask_extended) { Debug.Log($"({this.GetType().Name}) created unload_task for {id}"); }
        }

        return new_unloads;
    }

    // ON CANCEL / ON FAILED CALLBACKS
    protected void OnTaskCanceled(LoadTask task)
    {
        if (task.Type == TaskType.Load) { waiting_for_load.Remove(task.ID); }
        else if (task.Type == TaskType.Unload) { waiting_for_unload.Remove(task.ID); }
    }
    protected void OnTaskFailed(LoadTask task)
    {
        if (task.Type == TaskType.Load) { waiting_for_load.Remove(task.ID); }
        else if (task.Type == TaskType.Unload) { waiting_for_unload.Remove(task.ID); }
    }

    // MAIN RUN TASK METHOD

    public virtual void RunTask()
    {
        if (log_run && (waiting_load_tasks > 0 || waiting_unload_tasks > 0)) { Debug.Log($"({GetType().Name}) Running tasks ({load_task_per_run} loading & {unload_task_per_run} unloading per run)  : " + GetTasksDetails()); }

        BeforeRunTask();

        // we run the load & unload tasks
        for (int i=0;i<load_task_per_run;i++)
        {
            LoadTask load_task = get_first_not_ran_loading_task();
            if (load_task != null) { load_task.Run(this); continue; }
            break; // the first not ran task is null, no need to continue in loop
        }
        for (int i = 0; i < unload_task_per_run; i++)
        {
            LoadTask unload_task = get_first_not_ran_unloading_task();
            if (unload_task != null) { unload_task.Run(this); continue; }
            break; // the first not ran task is null, no need to continue in loop
        }

        // we update the states & remove the done tasks
        for (int i = load_tasks.Count - 1; i >= 0; i--)
        {
            load_tasks[i].UpdateState();
            if (load_tasks[i].IsDone)
            {
                load_tasks[i].OnCanceled -= OnTaskCanceled;
                load_tasks[i].OnFailed -= OnTaskFailed;
                load_tasks.RemoveAt(i);
            }
        }
        for (int i = unload_tasks.Count - 1; i >= 0; i--)
        {
            unload_tasks[i].UpdateState();
            if (unload_tasks[i].IsDone)
            {
                unload_tasks[i].OnCanceled -= OnTaskCanceled;
                unload_tasks[i].OnFailed -= OnTaskFailed;
                unload_tasks.RemoveAt(i);
            }
        }

        // load_tasks.RemoveAll(t => t.IsDone);
        // unload_tasks.RemoveAll(t => t.IsDone);
        AfterRunTask();
    }
    private int waiting_load_tasks => load_tasks.Count(t => t.IsWaiting);
    private int waiting_unload_tasks => unload_tasks.Count(t => t.IsWaiting);
    private LoadTask get_first_not_ran_loading_task()
    {
        for (int i = 0; i < load_tasks.Count; i++)
        {
            if (load_tasks[i].IsRunCompleted) { continue; }
            if (load_tasks[i].IsDone) { continue; }
            return load_tasks[i];
        }
        return null;
    }
    private LoadTask get_first_not_ran_unloading_task()
    {
        for (int i = 0; i < unload_tasks.Count; i++)
        {
            if (unload_tasks[i].IsRunCompleted) { continue; }
            if (unload_tasks[i].IsDone) { continue; }
            return unload_tasks[i];
        }
        return null;
    }
    protected virtual void BeforeRunTask() { }
    protected virtual void AfterRunTask() { }

    // LOAD & UNLOAD MAIN METHODS
    private bool load(string id, ref List<LoadTask> sub_tasks)
    {
        if (loaded_ids.Contains(id))
        {
            waiting_for_load.Remove(id);
            if (log_loading) { Debug.Log($"({GetType().Name}) Was already Loaded " + id); }
            return true;
        }

        if (Load(id, ref sub_tasks))
        {
            waiting_for_load.Remove(id);
            loaded_ids.Add(id);
            if (log_loading) { Debug.Log($"({GetType().Name}) Loaded " + id); }
            return true;
        }

        return false;
    }
    private bool unload(string id/*, out List<LoadTask> sub_tasks*/)
    {
        if (!loaded_ids.Contains(id))
        {
            waiting_for_unload.Remove(id);
            if (log_loading) { Debug.Log($"({GetType().Name}) Was already Unloaded " + id); }
            return true;
        }

        if (Unload(id))
        {
            waiting_for_unload.Remove(id);
            loaded_ids.Remove(id);
            if (log_loading) { Debug.Log($"({GetType().Name}) Unloaded " + id); }
            return true;
        }
        return false;
    }
    protected abstract bool Load(string id, ref List<LoadTask> sub_tasks);
    protected abstract bool Unload(string id);


    // GETTERS
    public virtual bool TryGetLoadTask(string id, out LoadTask task)
    {
        task = null;
        if (string.IsNullOrEmpty(id)) { return false; }
        for (int i = 0; i < load_tasks.Count; i++)
        {
            if (load_tasks[i].ID != id) { continue; }
            task = load_tasks[i];
            return true;
        }
        return false;
    }
    public virtual bool TryGetActiveLoadTask(string id, out LoadTask task)
    {
        task = null;
        if (string.IsNullOrEmpty(id)) { return false; }
        for (int i = 0; i < load_tasks.Count; i++)
        {
            if (load_tasks[i].IsDone) { continue; }
            if (load_tasks[i].ID != id) { continue; }
            task = load_tasks[i];
            return true;
        }
        return false;
    }
    public virtual bool TryGetUnloadTask(string id, out LoadTask task)
    {
        task = null;
        if (string.IsNullOrEmpty(id)) { return false; }
        for (int i = 0; i < unload_tasks.Count; i++)
        {
            if (unload_tasks[i].ID != id) { continue; }
            task = unload_tasks[i];
            return true;
        }
        return false;
    }
    public virtual bool TryGetActiveUnloadTask(string id, out LoadTask task)
    {
        task = null;
        if (string.IsNullOrEmpty(id)) { return false; }
        for (int i = 0; i < unload_tasks.Count; i++)
        {
            if (unload_tasks[i].IsDone) { continue; }
            if (unload_tasks[i].ID != id) { continue; }
            task = unload_tasks[i];
            return true;
        }
        return false;
    }
    public bool IsLoaded(string id) { return loaded_ids.Contains(id); }
    public bool WillBeLoaded(string id) { return waiting_for_load.Contains(id) || (loaded_ids.Contains(id) && !waiting_for_unload.Contains(id)); }
    public bool WillBeUnloaded(string id) { return waiting_for_unload.Contains(id) || (!loaded_ids.Contains(id) && !waiting_for_load.Contains(id)); }
    private string GetTasksDetails()
    {
        string debug = load_tasks.Count + " loading, " + unload_tasks.Count + " unloading ";
        foreach (LoadTask task in load_tasks)
        {
            debug += "\n  - " + task.GetDetails();
        }
        foreach (LoadTask task in unload_tasks)
        {
            debug += "\n  - " + task.GetDetails();
        }
        return debug;
    }


    // TASK
    [Serializable] public abstract class LoadTask
    {
        // type
        [SerializeField] protected TaskType type = TaskType.Default;
        public TaskType Type { get => type; }

        // state
        [SerializeField] protected TaskState state = TaskState.Waiting;
        public TaskState State { get => state; }

        // done
        protected bool run_completed = false;
        public bool IsWaiting => state == TaskState.Waiting;
        public bool IsRunCompleted => run_completed;
        public bool IsSuccessful => state == TaskState.Successful;
        public bool IsCanceled => state == TaskState.Canceled;
        public bool IsFailed => state == TaskState.Failed;
        public bool IsDone => IsSuccessful || IsCanceled || IsFailed;
        public System.Action<LoadTask> OnSuccess;
        public System.Action<LoadTask> OnCanceled;
        public System.Action<LoadTask> OnFailed;

        // ids
        [SerializeField] protected string id = "not_chosen_yet_thing";
        public string ID => id;
        public void SetID(string id) { this.id = id; }

        // sub tasks
        [SerializeReference] protected List<LoadTask> sub_tasks = new List<LoadTask>();


        ///
        //
        /// CONSTRUCTOR & METHODS
        //
        ///

        public LoadTask() {}

        // succeed & cancel & clear
        public void Succeed()
        {
            state = TaskState.Successful;
            OnSuccess?.Invoke(this);
        }
        public void Cancel()
        {
            if (IsDone) { return; }

            state = TaskState.Canceled;
            OnCanceled?.Invoke(this);

            // here we need to propagate cancel to sub task
            for (int i = sub_tasks.Count - 1; i >= 0; i--)
            {
                sub_tasks[i].Cancel();
            }
        }
        public void Fail()
        {
            if (IsDone) { return; }

            state = TaskState.Failed;
            OnFailed?.Invoke(this);
            Debug.LogWarning($"(Loader) Task Failed : {GetDetails()}");

            // here we need to propagate fail to sub task
            for (int i = sub_tasks.Count - 1; i >= 0; i--) { sub_tasks[i].Cancel(); }
        }
        public void Clear()
        {
            id = "";
            run_completed = false;
            times_this_task_ran = 0;
            state = TaskState.Waiting;
        }

        // run
        private int max_run_fails = 2;
        private int times_this_task_ran = 0;
        public void Run(Loader loader)
        {
            if (type == TaskType.Default) { Debug.LogError($"(Loader.LoadTask) Task of type {this.GetType().Name} can't run bc it is still TaskType.Default. Assign a task type in the constructor of {this.GetType().Name}"); return; }
            if (IsRunCompleted) { Debug.LogError($"(Loader.LoadTask) Task of type {this.GetType().Name} can't run bc it already ran successfully"); return; }

            state = TaskState.Running;
            if (times_this_task_ran == 0) { sub_tasks.Clear(); }
            times_this_task_ran++;

            bool failed_running = true;
            if (Type == TaskType.Load)
            {
                if (LoadedTheIDWithSuccess(id, loader, ref sub_tasks)) { failed_running = false; }
                // if (!LoadedTheIDWithSuccess(id, loader /*, ref sub_tasks*/)) { state = TaskState.Waiting; return; }
            }
            else if (Type == TaskType.Unload)
            {
                if (UnloadedTheIDWithSuccess(id, loader /*, ref sub_tasks*/)) { failed_running = false; }
                // if (!UnloadedTheIDWithSuccess(id, loader /*, ref sub_tasks*/)) { state = TaskState.Waiting; return; }
            }
            if (failed_running)
            {
                // ?? do we need to cancel the sub tasks here ? if we gathered some but finally we won't need them cause maybe we will recreate them ?
                // -> maybe we don't need to because the Loader returns existing tasks instead of re creating one if one is found ? idk
                state = TaskState.Waiting;
                if (times_this_task_ran >= max_run_fails) { Fail(); }
                return;
            }

            // here we successfully loaded/unloaded our thing !
            run_completed = true;

            // if we gathered new sub tasks, we add them
            // if (new_sub_tasks.Count > 0) { sub_tasks.AddRange(new_sub_tasks); }
            // no need for this anymore, since if the loading is not successful then we won't create any sub task
            // ! THIS NEEDS TO BE THE RULE, but is it doable ???
        }
        public void UpdateState()
        {
            if (state == TaskState.Waiting) { return; } // did not ran yet
            if (IsCanceled || IsFailed) { return; } // we are canceled / failed so no need to update the state anymore

            // we clear the done sub tasks
            for (int i = sub_tasks.Count - 1; i >= 0; i--)
            {
                if (sub_tasks[i].IsFailed) { Fail(); return; }
                if (!sub_tasks[i].IsDone) { continue; }
                sub_tasks.RemoveAt(i);
            }
            if (sub_tasks.Count > 0) { state = TaskState.WaitingSubTasks; return; }

            // else we are done !!
            Succeed();
        }

        // LOAD / UNLOAD METHODS
        public virtual bool LoadedTheIDWithSuccess(string id, Loader loader, ref List<LoadTask> sub_tasks)
        {
            if (!Load(id, loader, ref sub_tasks)) { return false; }
            return true;
        }
        public virtual bool UnloadedTheIDWithSuccess(string id, Loader loader/*, ref List<LoadTask> sub_tasks*/)
        {
            if (!Unload(id, loader/*, ref sub_tasks */)) { return false; }
            return true;
        }
        // we do this to prevent the Loader from exposing load(id) & unload(id)
        protected bool Load(string id, Loader loader, ref List<LoadTask> sub_tasks) { return loader.load(id, ref sub_tasks); }
        protected bool Unload(string id, Loader loader/*, ref List<LoadTask> sub_tasks*/) { return loader.unload(id/*, ref List<LoadTask> sub_tasks*/); }

        // GETTERS
        public string GetDetails()
        {
            string debug = $"{GetType().Name} for {type}-ing {id}. {state} (Ran : {run_completed})";
            if (sub_tasks.Count > 0) { debug += $"Has {sub_tasks.Count} sub tasks :"; }
            foreach (LoadTask sub in sub_tasks)
            {
                debug += "\n    - " + sub.GetDetails();
            }
            return debug;
        }
    }

}
public enum TaskState
{
    Waiting,
    Running,
    WaitingSubTasks,
    Canceled,
    Successful,
    Failed
}
public enum TaskType
{
    Default,
    Load,
    Unload
}