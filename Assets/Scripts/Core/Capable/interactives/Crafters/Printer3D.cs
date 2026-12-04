using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

public class Printer3D : Container, Interactable
{
    public InteractType InteractionType => InteractType.InteractableByMobsOnly;
    public InteractCapacity Interactor => null;
    public void OnInteract(Capable interactor) { }




    // PRINT MAIN METHOD
    public bool Print(PastaMeal meal)
    {
        if (print_coroutine != null) { return false; }

        // first we grab all the items of the meal, so they are removed from orderer's inventory
        List<Item> items = meal.GetItems();
        foreach(Item item in items) { Inventory.Grab(item); }

        // starts the coroutine
        print_coroutine = StartCoroutine(print_meal());
        return true;
    }

    // print coroutine
    public Vector2 plate_position = new Vector2(0f, 0.6666667f);
    private Coroutine print_coroutine = null;
    private IEnumerator print_meal()
    {

        // we destroy all our items
        List<Item> items = Inventory.GetAllItems();
        foreach (Item item in items) { CapableEngine.Instance.DespawnCapableAsync(item.data); }


        AnimPlayer.Play("open");
        while (AnimPlayer.IsPlaying("open")) { yield return null; }
        AnimPlayer.Play("craft");
        while (AnimPlayer.IsPlaying("craft")) { yield return null; }

        // we start loading the capable
        Task<Capable> task = CapableEngine.Instance.SpawnTemplateAsync("plate_full", asap: true, on_meal_loaded);
        // ensure the meal is loaded
        if (!task.IsCompleted) { yield return new WaitUntil(() => task.IsCompleted); }
        Debug.Log("(Printer3D) meal is done spawning :)");
        Pasta pastas = (Pasta)task.Result;
        if (pastas == null) { Debug.LogError($"(Printer3D) Spawned plate full but the capable is null wtf ??"); yield break; }
        pastas.gameObject.SetActive(true);
        _ = pastas.LoadHover(); // no need to wait for hover loading, otherwise it will break the animation
        // yield return new WaitUntil(() => load_hover_task.IsCompleted);

        AnimPlayer.Play("close");
        while (AnimPlayer.IsPlaying("close")) { yield return null; }

        print_coroutine = null;
    }
    private void on_meal_loaded(Capable meal)
    {
        // we make our SortingCapacity receive it
        // we disable the meal
        meal.gameObject.SetActive(false);
        if (meal is not Movable mov) { Debug.LogError($"(Printer3D) Tried to receive {meal.ID} but it is not movable"); return; }
        if (!TryGetCapacity(out SortingCapacity sc)) { Debug.LogError($"(Printer3D) Tried to receive {meal.ID} but we dont have any SortingCapacity"); return; }
        sc.ReceiveMovable(mov, transform.position + (Vector3)plate_position);
        Debug.Log($"(Printer3D) Meal {meal.ID} was succesfully received in the container");
    }

    protected override void FinalizeLoad()
    {
        if (data is not ContainerData cdata) { return; }
        if (!TryGetCapacity(out SortingCapacity sc)) { Debug.LogError($"(Printer3D) could not finalize load bc we have no sorting capacity ??"); return; }

        // here we suppose we have loaded contained capables
        foreach (string id in cdata.contained_capable_ids)
        {
            if (!CapableBank.Instance.TryGetLoadedCapable(id, out Capable capable))
            {
                Debug.LogError($"(Printer3D) Can't finalize load for contained capable {id} because bank has no corresponding loaded capable ://");
                continue;
            }
            if (capable is not Item item) { continue; }
            sc.ReceiveMovable(item, transform.position + (Vector3)plate_position);
        }
    }
}