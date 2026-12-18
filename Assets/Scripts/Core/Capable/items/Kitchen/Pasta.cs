using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.VisualScripting;
using UnityEngine;

public class Pasta : Item
{

    public override void OnInteract(Capable interactor)
    {
        if (Reference != "food:pastas") { base.OnInteract(interactor); return; }
        if (interactor != Controller.Capable) { base.OnInteract(interactor); return; }
        
        Debug.Log($"(Pasta) {ID} was interact by {interactor.ID} :D");

        // we check if we find a container above us
        Container container = GetComponentInParent<Container>();
        if (container != null) { container.FreeCapable(ID); }

        outro_cutscene();
    }
    private void outro_cutscene()
    {
        UI_Manager.Instance.GetPool<UI_CinematicPool>()?.PlayCinematic("outro");
        World.LazyInstance.data.story_data.ate_pasta = true;
        Debug.Log("(World - Cinematics) Playing intro cinematics");

        // despawn this capable
        CapableEngine.LazyInstance.DespawnCapableAsync(this.data);
    }


    // LOADING / UNLOADING
    public async Task LoadHover()
    {
        // Debug.Log($"(Pasta) {ID} Loading capacities : {string.Join(" ", dynamic_capacity_ids)}");
        if (CapableBank.LOG_CAPACITY_ASKING) { Debug.Log($"(Pasta) {data.id} loading capacities : {string.Join(" ", dynamic_capacity_ids)}"); }
        // CapacityEngine.Instance?.LoadCapacities(dynamic_capacity_ids, this);
        List<CapacityLoadTask> tasks = CapacityEngine.Instance?.LoadCapacitiesAsync(dynamic_capacity_ids);
        while (tasks.Count > 0)
        {
            for (int i=tasks.Count-1;i>=0;i--) { if (tasks[i].IsDone) { tasks.RemoveAt(i); } }
            await Task.Yield();
        }

        if (!TryGetCapacity(out HoverCapacity hc)) { Debug.LogError($"(Pasta) {ID} has no hover even tho we loaded dynamic capacities of it!!!"); return; }
        hc.HoverCollider.name = "pasta_collider";

        this.grabbed = false;
    }
    protected override async void FinalizeLoad()
    {
        base.FinalizeLoad();
        if (Reference != "food:pastas") { return; }
        await LoadHover();
    }

}