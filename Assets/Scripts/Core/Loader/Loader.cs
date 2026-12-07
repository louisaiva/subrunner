using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework.Interfaces;
using UnityEngine;


[Serializable] public abstract class Loader
{

    [Header("Load Parameters")]
    [Range(1, 300), SerializeField] private int run_every_x_frames = 1; // if 1 we run every frame
    [Range(1, 50), SerializeField] private int tasks_per_run = 2;
    public void SetTaskPerRun(int tpr) { tasks_per_run = tpr; }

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
    [SerializeField] protected bool log_success = false;
    [SerializeField] protected bool log_cancels = false;
    [SerializeField] protected bool log_fails = false;

    // CLEAR
    public virtual void Clear()
    {
        loaded_ids.Clear();
        waiting_for_load.Clear();
        waiting_for_unload.Clear();
        foreach (LoadTask task in load_tasks.Concat(unload_tasks))
        {
            unsubscribe_callbacks(task);
            task.Clear();
        }
        load_tasks.Clear();
        unload_tasks.Clear();
    }

    // ASK LOAD & ASK UNLOAD
    protected virtual List<T> AskLoad<T>(string[] ids, bool asap = false, TaskCallbacks cb = null) where T : LoadTask, new()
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
            new_loads.Add(load_task);
            subscribe_callbacks(load_task);
            
            // finally we can add it to our load_tasks list
            if (asap) { load_tasks.Insert(0, load_task); }
            else      { load_tasks.Add(load_task); }
            
            if (log_ask_extended) { Debug.Log($"({this.GetType().Name}) created load_task for {id}" + (asap ? " [asap]" : "")); }
        }
        
        // sets potential callbacks
        if (cb == null) { return new_loads; }
        foreach (T task in new_loads) { task.SetCallbacks(cb); }
        return new_loads;
    }
    protected virtual List<T> AskUnload<T>(string[] ids, bool asap = false, TaskCallbacks cb = null) where T : LoadTask, new()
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
            new_unloads.Add(unload_task);
            subscribe_callbacks(unload_task);

            // finally we can add it to our load_tasks list
            if (asap) { unload_tasks.Insert(0, unload_task); }
            else { unload_tasks.Add(unload_task); }

            if (log_ask_extended) { Debug.Log($"({this.GetType().Name}) created unload_task for {id}" + (asap ? " [asap]" : "")); }
        }

        // sets potential callbacks
        if (cb == null) { return new_unloads; }
        foreach (T task in new_unloads) { task.SetCallbacks(cb); }
        return new_unloads;
    }


    // ON CANCEL / ON FAILED CALLBACKS
    private void TaskSuccess(LoadTask task)
    {
        if (log_success) { Debug.Log($"(Loader) Task Success : {task.GetDetails()}".Green()); }
        if (task.Type == TaskType.Load) { waiting_for_load.Remove(task.ID); }
        else if (task.Type == TaskType.Unload) { waiting_for_unload.Remove(task.ID); }
        OnTaskSuccess(task);
    }
    private void TaskCanceled(LoadTask task)
    {
        if (log_cancels) { Debug.LogWarning($"(Loader) Task Canceled : {task.GetDetails()}".Yellow()); }
        if (task.Type == TaskType.Load) { waiting_for_load.Remove(task.ID); }
        else if (task.Type == TaskType.Unload) { waiting_for_unload.Remove(task.ID); }
        OnTaskCanceled(task);
    }
    private void TaskFailed(LoadTask task)
    {
        if (log_fails) { Debug.LogWarning($"(Loader) Task Failed : {task.GetDetails()}".Red()); }
        if (task.Type == TaskType.Load) { waiting_for_load.Remove(task.ID); }
        else if (task.Type == TaskType.Unload) { waiting_for_unload.Remove(task.ID); }
        OnTaskFailed(task);
    }
    protected virtual void OnTaskSuccess(LoadTask task) { }
    protected virtual void OnTaskCanceled(LoadTask task) { }
    protected virtual void OnTaskFailed(LoadTask task) { }

    // MAIN RUN TASK METHOD
    private int frames_since_last_run = 0;
    public void Update()
    {
        // run loader tasks
        frames_since_last_run++;
        if (frames_since_last_run < run_every_x_frames) { return; }
        frames_since_last_run = 0;
        RunTask();
    }
    private void RunTask()
    {
        if (log_run && (waiting_load_tasks > 0 || waiting_unload_tasks > 0)) { Debug.Log($"({GetType().Name}) Running tasks ({tasks_per_run} tasks per run)  : " + GetTasksDetails()); }

        BeforeRunTask();
        for (int i = 0; i < tasks_per_run; i++)
        {
            // we try to gather a load task or unload task
            LoadTask task;
            if (i%2 == 0) { task = get_first_not_ran_loading_task(); }
            else { task = get_first_not_ran_unloading_task(); }
            if (task != null) { task.Run(this); continue; }

            // else we could not find a task, we check the opposite
            if (i % 2 == 0) { task = get_first_not_ran_unloading_task(); }
            else { task = get_first_not_ran_loading_task(); }
            if (task != null) { task.Run(this); continue; }

            // else we have no left loading or unloading task, we can break out
            break;
        }

        // we update the states & remove the done tasks
        for (int i = load_tasks.Count - 1; i >= 0; i--)
        {
            load_tasks[i].UpdateState();
            if (load_tasks[i].IsDone)
            {
                unsubscribe_callbacks(load_tasks[i]);
                load_tasks.RemoveAt(i);
            }
        }
        for (int i = unload_tasks.Count - 1; i >= 0; i--)
        {
            unload_tasks[i].UpdateState();
            if (unload_tasks[i].IsDone)
            {
                unsubscribe_callbacks(unload_tasks[i]);
                unload_tasks.RemoveAt(i);
            }
        }

        // load_tasks.RemoveAll(t => t.IsDone);
        // unload_tasks.RemoveAll(t => t.IsDone);
        AfterRunTask();
    }
    private void subscribe_callbacks(LoadTask task)
    {
        task.OnSuccess += TaskSuccess;
        task.OnCanceled += TaskCanceled;
        task.OnFailed += TaskFailed;
    }
    private void unsubscribe_callbacks(LoadTask task)
    {
        task.OnSuccess -= TaskSuccess;
        task.OnCanceled -= TaskCanceled;
        task.OnFailed -= TaskFailed;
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
    protected bool load(string id, ref List<LoadTask> sub_tasks)
    {
        if (loaded_ids.Contains(id))
        {
            if (log_loading) { Debug.Log($"({GetType().Name}) Was already Loaded " + id); }
            return true;
        }

        if (Load(id, ref sub_tasks))
        {
            loaded_ids.Add(id);
            if (log_loading) { Debug.Log($"({GetType().Name}) Loaded " + id); }
            return true;
        }

        return false;
    }
    protected bool unload(string id, ref List<LoadTask> sub_tasks)
    {
        if (!loaded_ids.Contains(id))
        {
            if (log_loading) { Debug.Log($"({GetType().Name}) Was already Unloaded " + id); }
            return true;
        }

        if (Unload(id, ref sub_tasks))
        {
            loaded_ids.Remove(id);
            if (log_loading) { Debug.Log($"({GetType().Name}) Unloaded " + id); }
            return true;
        }
        return false;
    }
    protected abstract bool Load(string id, ref List<LoadTask> sub_tasks);
    protected abstract bool Unload(string id, ref List<LoadTask> sub_tasks);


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
        // ids
        [SerializeField] protected string id = "not_chosen_yet_thing";
        public string ID => id;
        public void SetID(string id) { this.id = id; }

        // type
        [SerializeField] protected TaskType type = TaskType.Default;
        public TaskType Type { get => type; }
        public bool IsLoad => type == TaskType.Load;
        public bool IsUnload => type == TaskType.Unload;

        // state
        [SerializeField] protected TaskState state = TaskState.Waiting;
        public TaskState State { get => state; }

        // done
        protected bool run_completed = false;
        public bool IsWaiting => state == TaskState.Waiting;
        public bool IsRunCompleted => run_completed;
        public bool IsSuccessful => state == TaskState.Successful;
        public bool IsCanceled => state == TaskState.Canceled;
        // protected virtual bool cancel_when_sub_tasks_are_canceled => false;
        public bool IsFailed => state == TaskState.Failed;
        public bool IsDone => IsSuccessful || IsCanceled || IsFailed;
        public System.Action<LoadTask> OnSuccess;
        public System.Action<LoadTask> OnCanceled;
        public System.Action<LoadTask> OnFailed;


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
            ClearCallbacks();
        }
        // public void Cancel()
        // {
        //     if (IsDone) { return; }
        //     try_to_succeed_task_if_almost_successful();

        //     state = TaskState.Canceled;
        //     OnCanceled?.Invoke(this);

        //     // here we need to propagate cancel to sub task
        //     for (int i = sub_tasks.Count - 1; i >= 0; i--)
        //     {
        //         sub_tasks[i].Cancel();
        //     }

        //     // ! we don't want to clear the id flag here !! some methods (CapableLoader.LoadImmediatley()) 
        //     // are using the id flag to immediately load the capacities just after Canceleing
        // }
        public void Cancel()
        {
            if (IsDone) { return; }

            // here we need to propagate cancel to sub task
            for (int i = sub_tasks.Count - 1; i >= 0; i--)
            {
                sub_tasks[i].Cancel();
                if (!sub_tasks[i].IsRunCompleted) { sub_tasks.RemoveAt(i); }
                else if (sub_tasks[i].IsSuccessful) { sub_tasks.RemoveAt(i); }
            }

            // here, only the subtasks that ran but could not finalize - and went cancel -
            // are still in the sub_tasks list.

            // then we have 3 choices :
            //  - if did not ran : Cancel
            //  - if ran and still have sub tasks (means some could not finalize), then we cancel
            //  - if ran and have no sub tasks (means every one could finalize), we succeed
            if (IsRunCompleted && sub_tasks.Count == 0) { Succeed(); return; }
            
            state = TaskState.Canceled;
            OnCanceled?.Invoke(this);
            ClearCallbacks();
        }
        public void Fail()
        {
            if (IsDone) { return; }

            // here we need to propagate fail to sub task
            for (int i = sub_tasks.Count - 1; i >= 0; i--) { sub_tasks[i].Cancel(); }

            state = TaskState.Failed;
            OnFailed?.Invoke(this);
            ClearCallbacks();
        }
        public void Clear()
        {
            if (!IsDone) { Cancel(); }
            id = "";
            run_completed = false;
            times_this_task_ran = 0;
            state = TaskState.Waiting;
            ClearCallbacks();
        }

        // cleaning cancel
        private static Stack<LoadTask> tasks_to_succeed = new Stack<LoadTask>();
        private static bool log_cleaning = true;
        protected void try_to_succeed_task_if_almost_successful()
        {
            // this method is a temp fix for the precises edge-cases when
            // we have a fully ran task but we cancel it before the finalization.
            // this edge-case bug can produce integrity errors between the bank and the loader
            // so, if this task AND ALL THEIR SUBTASKS completed their ran, we call Success() on it
            // so it fires the events, and so finalize everything properly before canceling it

            tasks_to_succeed.Clear(); // we build a stack so we know which tasks to succeed in which order
            bool all_subtasks_ran = check_if_subtasks_are_almost_successful_recursively(this, ref tasks_to_succeed);
            if (!all_subtasks_ran) { return; } // no need to do extra work, a sub task did not ran so blah

            if (log_cleaning) { Debug.Log($"(LoadTask - Cancel) Specific edge-case where the task {ID} should be finalized before being canceled : {GetDetails()}"); }

            // here, all the subtasks ran successfully !
            // we can now update their state from bottom to top
            // which will trigger success or fail (or cancel in some cases)
            while (tasks_to_succeed.Count > 0) { tasks_to_succeed.Pop().UpdateState(); }
        }
        protected bool check_if_subtasks_are_almost_successful_recursively(LoadTask task, ref Stack<LoadTask> stack)
        {
            // returns false if the task did not ran or canceled or failed, true otherwise
            if (!task.IsRunCompleted) { return false; }
            if (/* task.IsCanceled ||  */task.IsFailed) { return false; }
            stack.Push(task);
            foreach (LoadTask subtask in task.sub_tasks)
            {
                if (!check_if_subtasks_are_almost_successful_recursively(subtask, ref stack)) { return false; } // a leaf somewhere did not ran
            }
            return true;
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
                if (LoadedTheIDWithSuccess(id, loader)) { failed_running = false; }
            }
            else if (Type == TaskType.Unload)
            {
                if (UnloadedTheIDWithSuccess(id, loader)) { failed_running = false; }
            }
            if (failed_running)
            {
                // ?? do we need to cancel the sub tasks here ? if we gathered some but finally we won't need them cause maybe we will recreate them ?
                // -> maybe we don't need to because the Loader returns existing tasks instead of re creating one if one is found ? idk
                state = TaskState.Waiting;
                if (times_this_task_ran >= max_run_fails) { Cancel(); }
                return;
            }

            // here we successfully loaded/unloaded our thing !
            run_completed = true;

            // if we gathered new sub tasks, we add them
            // if (new_sub_tasks.Count > 0) { sub_tasks.AddRange(new_sub_tasks); }
            // no need for this anymore, since if the loading is not successful then we won't create any sub task
            // - ! THIS NEEDS TO BE THE RULE, but is it doable ???
            // ! edit 3/12 no lol this is clearly not doable, so we need to find a way to reverse back the changes we made
            // maybe easily just reversing the successful sub tasks til now
        }
        public void UpdateState()
        {
            if (state == TaskState.Waiting) { return; } // did not ran yet
            if (IsDone) { return; } // we are canceled / failed so no need to update the state anymore

            // we clear the done sub tasks
            for (int i = sub_tasks.Count - 1; i >= 0; i--)
            {
                if (sub_tasks[i].IsFailed) { Fail(); return; }
                // if (cancel_when_sub_tasks_are_canceled && sub_tasks[i].IsCanceled) { Cancel(); return; }
                if (!sub_tasks[i].IsDone) { continue; }
                
                // here we need to remember which sub tasks were fully done (successful ?) so we can reverse them later ?
                // or is there any partial other final state possible for a canceled/failed task ? if so then this is becoming
                // really complex, I don't want to remember everything so maybe just reverse the successful ones should be enough for now :)
                sub_tasks.RemoveAt(i);
            }
            if (sub_tasks.Count > 0) { state = TaskState.WaitingSubTasks; return; }

            // else we are done !!
            Succeed();
        }

        // LOAD / UNLOAD METHODS
        public virtual bool LoadedTheIDWithSuccess(string id, Loader loader)
        {
            if (!Load(id, loader)) { return false; }
            return true;
        }
        public virtual bool UnloadedTheIDWithSuccess(string id, Loader loader)
        {
            if (!Unload(id, loader)) { return false; }
            return true;
        }
        // we do this to prevent the Loader from exposing load(id) & unload(id)
        protected bool Load(string id, Loader loader) { return loader.load(id, ref sub_tasks); }
        protected bool Unload(string id, Loader loader) { return loader.unload(id, ref sub_tasks); }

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

        // CALLBACKS
        private TaskCallbacks callbacks = null;
        public void SetCallbacks(TaskCallbacks cb)
        {
            if (cb.on_success_callback != null) { OnSuccess += cb.on_success_callback; }
            if (cb.on_cancel_callback != null) { OnCanceled += cb.on_cancel_callback; }
            if (cb.on_success_callback != null) { OnFailed += cb.on_success_callback; }
            callbacks = cb;
        }
        public void ClearCallbacks()
        {
            if (callbacks == null) { return; }
            if (callbacks.on_success_callback != null) { OnSuccess -= callbacks.on_success_callback; }
            if (callbacks.on_cancel_callback != null) { OnCanceled -= callbacks.on_cancel_callback; }
            if (callbacks.on_success_callback != null) { OnFailed -= callbacks.on_success_callback; }
            callbacks = null;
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
public class TaskCallbacks
{
    public Action<Loader.LoadTask> on_success_callback = null;
    public Action<Loader.LoadTask> on_cancel_callback = null;
    public Action<Loader.LoadTask> on_fail_callback = null;
}