using UnityEngine;
using TMPro;
using System.Collections.Generic;

public class PoolersDebug : MonoBehaviour, MultipleDebuggable
{

    // chunks
    [SerializeField] private int chunks_instanciated = 0;
    [SerializeField] private int chunks_sleeping = 0;
    [SerializeField] private int chunks_loaded = 0;
    // private Dictionary<string, int> capablesTypesCount = new Dictionary<string, int>(); // count of each type of beings

    // capables
    [SerializeField] private int capables_instanciated = 0;
    [SerializeField] private int capables_sleeping = 0;
    [SerializeField] private int capables_loaded = 0;
    
    // capacities
    [SerializeField] private int capacities_instanciated = 0;
    [SerializeField] private int capacities_sleeping = 0;
    [SerializeField] private int capacities_loaded = 0;


    // START
    private void Start()
    {
        DebugManager.Instance.AddDebuggable(this, "poolers");
    }

    // DEBUGGABLE
    public string GetDebugText() => string.Join("\n", GetDebugLines());
    public List<string> GetDebugLines()
    {
        // we return a list of strings, one line for total capables count, and one for each type of capable with its count
        List<string> lines = new List<string>
        {
            // chunks
            "chunks :",
            " > instantiated : " + chunks_instanciated,
            " > sleeping : " + chunks_sleeping,
            " > loaded : " + chunks_loaded,

            // capables
            "",
            "capables :",
            " > instantiated : " + capables_instanciated,
            " > sleeping : " + capables_sleeping,
            " > loaded : " + capables_loaded,

            // capacities
            "",
            "capacities :",
            " > instantiated : " + capacities_instanciated,
            " > sleeping : " + capacities_sleeping,
            " > loaded : " + capacities_loaded,

        };
        return lines;
    }



    // CHUNKS ENTRIES
    internal void OnChunkInstantiated() { chunks_instanciated++; chunks_loaded++; }
    internal void OnChunkUnslept() { chunks_sleeping--; chunks_loaded++; }
    internal void OnChunkSlept() { chunks_sleeping++; chunks_loaded--; }
    internal void OnUnsleepyChunkDestroyed() { chunks_instanciated--; chunks_loaded--; }
    internal void OnSleepyChunkDestroyed() { chunks_instanciated--; chunks_sleeping--; }

    // CAPABLES ENTRIES
    internal void OnCapableInstantiated() { capables_instanciated++; capables_loaded++; }
    internal void OnCapableUnslept() { capables_sleeping--; capables_loaded++; }
    internal void OnCapableSlept() { capables_sleeping++; capables_loaded--; }
    internal void OnUnsleepyCapableDestroyed() { capables_instanciated--; capables_loaded--; }
    internal void OnSleepyCapableDestroyed() { capables_instanciated--; capables_sleeping--; }

    // CAPABLES ENTRIES
    internal void OnCapacityInstantiated() { capacities_instanciated++; capacities_loaded++; }
    internal void OnCapacityUnslept() { capacities_sleeping--; capacities_loaded++; }
    internal void OnCapacitySlept() { capacities_sleeping++; capacities_loaded--; }
    internal void OnUnsleepyCapacityDestroyed() { capacities_instanciated--; capacities_loaded--; }
    internal void OnSleepyCapacityDestroyed() { capacities_instanciated--; capacities_sleeping--; }
}