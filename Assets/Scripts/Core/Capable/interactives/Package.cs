using System.Collections;
using UnityEngine;

public class Package : Movable, EndlessInteractable, TurnableIntoItem
{
    public InteractCapacity Interactor => null;
    public InteractType InteractionType => InteractType.Other;


    [Header("Turnable Into Item Settings")]
    public static ItemData PackageItemData = new ItemData()
    {
        reference = "leftover:package",
        max_qty = 16,
        item_description = "some rests of a package, maybe it can be useful ? i like the smell of cardboard boxes, it reminds me of my childhood",
    };
    public ItemData ItemDataInfo { get => PackageItemData; }
    public static DropParameters PackageDropParameters = new DropParameters()
    {
        random_direction = true,
        drop_magnitude = 0.01f,
        lock_magnitude = false,
        set_is_trigger = false,
        add_tiny_delta_direction = true,
        offset_drop = new Vector2(0f, 0.05f)
    };
    public DropParameters DropParameters { get => PackageDropParameters; }

    private bool is_turning_to_item = false;

    // ON INTERACT
    private float drop_animation_percentage = 0.4f; // the percentage of the animation duration at which we drop the items
    public void OnInteract(Capable interactor)
    {
        if (is_turning_to_item) { return; }
        AnimPlayer.AddToPile("idle_open");
        StartCoroutine(turn_into_leftover());
    }
    public void OnEndlessInteract(Capable interactor) => OnInteract(interactor);
    private IEnumerator turn_into_leftover()
    {
        is_turning_to_item = true;

        // disable the hover & feet
        if (TryGetCapacity(out HoverCapacity hover)) { hover.gameObject.SetActive(false); }
        AddEffect(Effect.SemiGhost, timetolive:15f);

        // we play anim
        AnimPlayer.Play("interact");
        float percentage = 0f;
        bool dropped_items = false;
        while (AnimPlayer.IsShowing("interact"))
        {
            if (dropped_items) { yield return null; continue; }

            // we check the percentage
            percentage = AnimPlayer.GetCurrentAnimPercentDone();
            if (percentage >= drop_animation_percentage)
            {
                // apply custom parameters
                DropParameters param = DropParameters.Duplicate();
                if (Inventory != null && Inventory.Count == 1)
                {
                    param.add_tiny_delta_direction = false;

                    // specific adjustement for first shoes package,
                    // will set the feet collider to is trigger on drop, so the shoes stays
                    // in the very precise position so it is BEAUTIFUL
                    if (Inventory.Items[0].Reference == "shoes:carbon") { param.set_is_trigger = true; }
                }

                // we drop the items
                this.DropAllItems(parameters: param);
                dropped_items = true;
            }

            yield return null;
        }
        CapableEngine.Instance.TurnToItemAsync(this, "package_leftover", "idle_open");
        is_turning_to_item = false;
    }
    private void cancel_coroutine()
    {
        StopAllCoroutines();
        is_turning_to_item = false;
    }


    // DATA LOADING
    public static void PopulateEmptyBox(ref CapableData data)
    {
        if (data.inventory == null) { return; }
        if (data.inventory.ItemsCount() > 0) { return; }

        int random_eggs_to_add = Random.Range(1, 4);
        for (int i = 0; i < random_eggs_to_add; i++)
        {
            ItemData egg = CapableEngine.Instance.DuplicateTemplate("spawn_egg") as ItemData;
            if (!data.inventory.AddItem(egg))
            {
                Debug.LogError("(Package - LoadData) Failed to add egg to package inventory.");
                // don't uncomment this, it will throw when we will rework the ItemPoolData add item with reference check, etc
                // but if we comment this we will never see that it is broken, soooo leave it like this ehe :D
                // means fewer future debug time !!!!!!!
                // edit 03/12 -> omg yeah it was really helpful :3 gj keep going buddy
            }
        }
    }
    public override void LoadData(CapableData data)
    {
        // we cancel the coroutine
        cancel_coroutine();

        /* if (data.inventory != null && data.inventory.ItemsCount() == 0)
        {
            int random_eggs_to_add = Random.Range(1, 4);
            for (int i=0; i<random_eggs_to_add; i++)
            {
                ItemData egg = CapableEngine.Instance.DuplicateTemplate("spawn_egg") as ItemData;
                if (!data.inventory.AddItem(egg))
                {
                    Debug.LogError("(Package - LoadData) Failed to add egg to package inventory.");
                    // don't uncomment this, it will throw when we will rework the ItemPoolData add item with reference check, etc
                    // but if we comment this we will never see that it is broken, soooo leave it like this ehe :D
                    // means fewer future debug time !!!!!!!
                    // edit 03/12 -> omg yeah it was really helpful :3 gj keep going buddy
                }
            }
        } */


        base.LoadData(data);
    }
    public override void UnloadData()
    {
        // we cancel the coroutine
        cancel_coroutine();
        base.UnloadData();
    }

}