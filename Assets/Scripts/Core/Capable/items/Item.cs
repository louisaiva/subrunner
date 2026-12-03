using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
/// <summary>
/// Item is a Movable that can be grabbed by other Capables with InteractCapacity.
/// </summary>
public class Item : Movable, EndlessInteractable
{

    [Header("Item")]
    public ItemData idata => (ItemData)data;
    [SerializeField] private string _reference = "category:item";
    public string Reference
    {
        get => _reference;
        set
        {
            if (_reference == value) { return; }
            _reference = value;
            OnReferenceChanged?.Invoke(this);
        }
    }
    public string PrefixReference
    {
        get
        {
            if (!Reference.Contains(":")) { return Reference; }
            return Reference.Split(':')[0];
        }
    }
    public string SuffixReference
    {
        get
        {
            if (!Reference.Contains(":")) { return Reference; }
            return Reference.Split(':')[1];
        }
    }
    public Action<Item> OnReferenceChanged = delegate { };
    public Color Color = Color.yellow;
    public int MaxQty = 1;
    public bool Stackable { get => MaxQty > 1; }
    public string ItemDescription = "description of the item";

    // GRAB / DROP / PLACING
    [SerializeField] protected bool grabbed = false;
    public bool Grabbed { get => grabbed; }
    

    // events
    public event Action<Item, Capable> OnGrabbed = delegate { };
    public event Action<Item> OnDropped = delegate { };

    // HOLDER
    public Capable Holder { get { return ItemPoolHolder?.Capable; } }
    private ItemPool _item_pool_holder = null;
    public ItemPool ItemPoolHolder
    {
        get
        {
            if (_item_pool_holder != null) { return _item_pool_holder; }
            if (transform.parent == null) { return null; }
            List<ItemPool> pools_in_parents = transform.parent.GetComponents<ItemPool>().ToList();
            for (int i = 0; i < pools_in_parents.Count; i++)
            {
                if (pools_in_parents[i].HasItem(this)) { _item_pool_holder = pools_in_parents[i]; return _item_pool_holder; }
            }
            return _item_pool_holder;
        }
    }



    /// <summary>
    /// Return true if the item pass the string rule in parameter.
    /// The rule must be in format "category:item,category:item, ..."
    /// If one of the rule match the Reference, it passes, otherwise it return false (understand the "," as a OR)
    /// you don't have to write the precise item name if you want all the category to pass
    /// ex: the item "food:meat" passes the rule "food,weapon:katana"
    /// but the item "weapon:shuriken" does not
    /// 
    /// you can also make the inverse of a rule with "!" ex : item "weapon:katana" does not pass the "!weapon" rule
    ///
    /// but careful only ONE rule needs to pass for the whole rule set to pass. so if you put "!laptop,!module",
    /// both "laptop:blue" & "module:cpu" items validate the rule bcz laptop:blue is no module & module:cpu is not laptop ;-;
    /// 
    /// you can specify ";" caracters instead of "," to split the rule into 2 rules that need both to passes in order for the full rule to pass (it is kind of a AND door)
    /// ex : "laptop:blue" & "module:cpu" both do NOT pass the rule "!laptop;!module"
    /// 
    /// finally "|" is the higher OR door that wins over ";".
    /// ex : item "food:pasta" passes the rule "food|!food;!pot:clean"
    /// 
    /// </summary>
    /// <param name="item_rule">the rule to test the item</param>
    /// <returns>true if the item pass the rule, false otherwise</returns>
    public bool ValidateRule(string rule)
    {
        return ValidateRule(rule, Reference, GetType());
    }
    public static bool ValidateRule(string rule, string reference, Type type)
    {

        // all items passes an empty rule
        if (rule == "") { return true; }

        // [OR] - we need at least one rule to be valid
        if (rule.Contains("|"))
        {
            string[] rules = rule.Split('|');
            for (int i = 0; i < rules.Length; i++)
            {
                if (ValidateRule(rules[i], reference, type)) { return true; }
            }
            return false;
        }

        // [AND] - we need ALL rules to be valid 
        if (rule.Contains(";"))
        {
            string[] rules = rule.Split(';');
            for (int i = 0; i < rules.Length; i++)
            {
                if (!ValidateRule(rules[i], reference, type)) { return false; }
            }
            return true;
        }

        // [OR] - we need at least one rule to be valid
        if (rule.Contains(","))
        {
            string[] rules = rule.Split(',');
            for (int i = 0; i < rules.Length; i++)
            {
                if (ValidateRule(rules[i], reference, type)) { return true; }
            }
            return false;
        }

        // we have only one rule, we check the rule

        // [NOT] - check for negation
        if (rule.StartsWith("!")) { return !ValidateRule(rule.Substring(1), reference, type); }

        // check special rule
        if (rule == "usable") { return GameManager.IsKind(type, typeof(Usable)); }
        if (rule == "device") { return GameManager.IsKind(type, typeof(Device)); }
        if (rule == "virtual")
        {
            if (reference.StartsWith("key:")) { return true; }
            if (reference.StartsWith("file:")) { return true; }
            if (reference.StartsWith("program:")) { return true; }
            if (reference.StartsWith("exploit:")) { return true; }
            return false;
        }

        // specific item -> we check if the item is the same
        if (rule.Contains(":")) { return reference == rule; }

        // we check if the item is in the category
        if (reference.Contains(rule)) { return true; }

        return false;
    }
    public static bool ValidateRule(string rule, string reference, string type_name)
    {
        // we get the type from the name
        return ValidateRule(rule, reference, Type.GetType(type_name));
    }



    // INTERACTABLE
    public InteractCapacity Interactor => null;
    public InteractType InteractionType => InteractType.Item;
    public virtual void OnInteract(Capable interactor)
    {
        if (interactor.Inventory == null) { return; }
        interactor.Inventory.Grab(this);
    }
    public void OnEndlessInteract(Capable interactor) { OnInteract(interactor); }



    // BEING GRABBED / DROPPED
    public virtual void BeGrabbed(Capable grabber)
    {
        // we free the item from room so the trigger event are not called after
        CapableEngine.Instance?.OnItemGrabbed(this);

        grabbed = true;
        idata.is_grabbed = true; // we set this to true before calling on_grabbed so the events are triggered with the correct value
        on_grabbed();

        // we load the capacities we have not load yet & remove the room
        if (CapacityEngine.Instance != null)
        {
            if (CapableBank.LOG_CAPACITY_ASKING) { Debug.Log($"(Item - OnGrabbed) {data.id} unloading capacities : {string.Join(" ", dynamic_capacity_ids)}"); }
            CapacityEngine.Instance.UnregisterCapacities(dynamic_capacity_ids, this);
            CapacityEngine.Instance.UnloadCapacitiesAsync(dynamic_capacity_ids);
        }

        // finally we reset the holder (so next time we check for it it will recalculate it)
        _item_pool_holder = null;
    }
    public virtual void BeDropped(Capable dropper)
    {
        if (!Loaded) { Debug.LogError("(Item - BeDropped) trying to drop an item that is not loaded"); return; }

        grabbed = false;
        idata.is_grabbed = false; // we set this to false before calling on_dropped so the events are triggered with the correct value
        on_dropped();

        // we load the capacities and get a room
        /* if (CapableBank.LOG_CAPACITY_ASKING) { Debug.Log($"(Item - OnDropped) {data.id} loading capacities : {string.Join(" ", dynamic_capacity_ids)}"); }
        CapacityEngine.Instance?.LoadCapacitiesAsync(dynamic_capacity_ids); */
        
        // we load the capacities we have not load yet & remove the room
        if (CapacityEngine.Instance != null)
        {
            if (CapableBank.LOG_CAPACITY_ASKING) { Debug.Log($"(Item - OnDropped) {data.id} loading capacities : {string.Join(" ", dynamic_capacity_ids)}"); }
            List<CapacityLoadTask> tasks = CapacityEngine.Instance.LoadCapacitiesAsync(dynamic_capacity_ids);
            if (tasks != null) { tasks.ForEach(t => t.OnSuccess += on_capacity_done_loading); }
        }

        CapableEngine.Instance?.OnItemDropped(this);

        // finally we reset the holder
        _item_pool_holder = null;
    }


    // CAPACITIES LOADING ON GRABBED/DROPPED CALLBACK
    private void on_capacity_done_loading(Loader.LoadTask task)
    {
        task.OnSuccess -= on_capacity_done_loading;

        if (task is not CapacityLoadTask) { return; }
        Capacity capa = CapacityBank.Instance.GetLoadedCapacity(task.ID);
        if (capa == null) { Debug.LogError($"(Item) Dynamic capacity {task.ID} is done loading but it is null ??"); return; }
        RegisterCapacity(capa);

        // we set the parent & local pos
        capa.transform.SetParent(transform);
        capa.transform.localPosition = capa.data.local_position;

        if (!capa.Ready) { capa.BeReady(); }
    }


    // MAIN LOW LEVEL ON GRABBED & ON DROPPED & STATE METHODS
    protected virtual async void on_grabbed()
    {
        update_state();

        await System.Threading.Tasks.Task.Yield();
        if (this == null) { return; } // in case the item was destroyed during the await

        // we call the event
        OnGrabbed?.Invoke(this, Holder);
    }
    protected virtual void on_dropped()
    {
        // ! if this method become async and the update_state() is delayed be careful about DropEngine
        // for now we update the is_trigger state right after the update state to override its is_trigger
        // feet collider setting, so be aware of this !

        // check if we are not destroyed
        if (going_to_be_destroyed) { return; }

        update_state();

        // we call the event
        OnDropped?.Invoke(this);
    }
    protected virtual void update_state()
    {

        // RENDERERs
        transform.localScale = Vector3.one;
        if (Grabbed)
        {
            AnimPlayer.Hide();

            if (Inventory != null)
            {
                List<Item> items = Inventory.Items;
                for (int i = 0; i < items.Count; i++) { items[i].AnimPlayer.Hide(); }
            }

            // disable rigidbody & feet
            if (FeetCollider != null) { FeetCollider.enabled = false; }

            // we remove the rigidbody
            if (Rb != null) { Destroy(Rb); }

            // we set the effect IsBeingCarried to -888f (infinite time)
            AddEffect(Effect.BeingCarried, -888f);

            // we remove all the forces
            ClearForces();
        }
        else
        {
            AnimPlayer.Show();

            if (Inventory != null)
            {
                List<Item> items = Inventory.Items;
                for (int i = 0; i < items.Count; i++) { items[i].AnimPlayer.Show(); }
            }

            // enable rigidbody & feet
            if (FeetCollider != null)
            {
                FeetCollider.enabled = true;
                FeetCollider.isTrigger = false;
            }

            // we add the rigidbody
            if (Rb == null)
            {
                gameObject.AddComponent<Rigidbody2D>();
                Rb.gravityScale = 0;
                Rb.freezeRotation = true;
            }

            // we remove the being carried effect
            RemoveEffect(Effect.BeingCarried);
        }
    }



    /// <summary>
    /// this is for getting the real room of the capable,
    /// which means either the room of it, either its Container/Upper inventory one.
    /// </summary>
    public override string GetRealRoom()
    {
        string room = base.GetRealRoom();
        if (!string.IsNullOrEmpty(room)) { return room; }

        // else the item is not in a container
        // and not also on the ground EXCEPT if it was just dropped
        if (!Grabbed) { return "item_was_just_dropped"; }

        return Holder?.GetRealRoom();
    }





    ///
    //
    /// DATA MANAGEMENT
    //
    ///




    // LOAD / GET DATA
    protected List<string> dynamic_capacity_ids = new List<string>(); // this list is used to store the capacities that are loaded dynamically on grab, so we can unload them on drop
    public override List<string> CapacitiesToLoad
    {
        get
        {
            List<string> capacities = base.CapacitiesToLoad;
            for (int i=0;i<dynamic_capacity_ids.Count;i++)
            {
                if (capacities.Contains(dynamic_capacity_ids[i])) {continue; }
                capacities.Add(dynamic_capacity_ids[i]);
            }
            return capacities;
        }
    }
    public override void LoadData(CapableData data)
    {
        if (data is not ItemData idata)
        {
            Debug.LogError($"(Item - LoadData) The data provided is not of type ItemData for item '{name}'");
            return;
        }

        // we store our dynamic capacities ids
        dynamic_capacity_ids = CapacityEngine.Instance.GetDynamicItemCapacitiesIDs(idata, out List<string> static_ids);
        if (CapableEngine.Loader.log_data) { Debug.Log($"(Item - LoadData) {data.id} received dynamic capacitiies ids : {(dynamic_capacity_ids.Count == 0 ? "NONE" : string.Join(", ", dynamic_capacity_ids))}"); }
        
        // readme : this was a great trick i was doing when we were loading the capacities in the Capable.LoadData() method.
        // this is not the case anymore (> subrunner 1.5.3d) because the capacity loading is handled by CapacityLoader ://
        // see you little trick ! have a nice life buddyy
        // // we do a trick to make base.LoadData(data) only load the capacities we want to !
        // if (idata.is_grabbed) // if we are grabbed, we only load the static capacities, the dynamic ones will be loaded only when dropped
        // {
        //     data.capacities_ids = static_ids;
        // }
        base.LoadData(data);
        // if (idata.is_grabbed)
        // {
        //     data.capacities_ids.AddRange(dynamic_capacity_ids); // we restore the dynamic capacities ids list in case we need it later
        // }

        // we load the item data
        this.Reference = idata.reference;
        this.Color = idata.color;
        this.MaxQty = idata.max_qty;
        this.ItemDescription = idata.item_description;
        this.grabbed = idata.is_grabbed;

        // and update the grab n place state (which reenable renderers, rigidbody, feet, etc... based on the grabbed / placed state)
        update_state();
    }
    public override ICapableData GetStaticData()
    {
        ItemData static_data = new ItemData((CapableData)base.GetStaticData())
        {
            // set item data things
            reference = this.Reference,
            color = this.Color,
            max_qty = this.MaxQty,
            item_description = this.ItemDescription,
            is_grabbed = GetStaticGrabbed()
        };

        return static_data;
    }
    public bool GetStaticGrabbed()
    {
        // we need to check if we have another capable in our parents or above, if yes it means we are grabbed
        if (transform.parent == null) { return false; }
        Capable parent_capable = transform.parent.GetComponentInParent<Capable>(includeInactive: true);
        return parent_capable != null;
    }
    public override void SaveInstanceData()
    {
        base.SaveInstanceData();

        if (data is not ItemData item_data) { return; }
        item_data.is_grabbed = Grabbed;
    }
}



// ITEM DATA
[Serializable] public class ItemData : CapableData
{
    [KindData] public string reference;
    [KindData] public Color color;
    [KindData] public int max_qty;
    [KindData] public string item_description;
    [InstanceData] public bool is_grabbed; // only a flag, for the CapacityEngine to know which capacities not to load

    // CONSTRUCTOR
    public ItemData() : base() { }
    public ItemData(CapableData parent) : base(parent) { }

    // DUPLICATE
    public override ICapableData Duplicate()
    {
        return new ItemData(base.Duplicate() as CapableData)
        {
            reference = this.reference,
            color = this.color,
            max_qty = this.max_qty,
            item_description = this.item_description,
            is_grabbed = this.is_grabbed
        };
    }

    // GET DETAILS
    public override string GetDetails()
    {
        string details = base.GetDetails();
        details += $"  - reference : {reference}\n";
        details += $"  - color : {color}\n";
        details += $"  - max_qty : {max_qty}\n";
        details += $"  - item_description : {item_description}\n";
        details += $"  - is_grabbed : {is_grabbed}\n";
        return details;
    }



    // VALIDATE RULE
    public bool ValidateRule(string rule)
    {
        // todo : fix
        // ! kind is the kind of the data, not the item !!!
        // -> will work for reference check but not specific kind checks like "Usable", "Device" etc
        return Item.ValidateRule(rule, reference, kind);
    }



    // METAMORPHING FROM CAPABLE TO ITEM
    public virtual void InitFromCapable(CapableData capdata, ItemData template = null)
    {
        // we transfer some of the capable data to the corpse data
        position = capdata.position;
        orientation = capdata.orientation;
        tag = capdata.tag;

        // anim data
        if (capdata.anim_data != null)
        {
            AnimPlayerData new_anim_data = capdata.anim_data.Duplicate();
            new_anim_data.anim_capacity_priorities = this.anim_data.anim_capacity_priorities; // we keep the same anim capa priorities as the corpse template (ex : corpse anim capa priorities will be different from player anim capa priorities for example, because we want the corpse to play the "die" animation which has a higher priority than the "walk" animation for example, while for the player we want the "walk" animation to have a higher priority than the "die" animation for example)
            anim_data = new_anim_data;
        }

        if (template is null)
        {
            string entity_type = capdata.kind.ToLowerInvariant();
            
            // set default item data things
            reference = "leftover:" + entity_type;
            color = Color.softRed;
            max_qty = 24;
            item_description = "a \"thing\" coming from a " + entity_type + ". I don't really want to know more about it, since it definitely involved dark magic and forbidden science. Do not get closer";
            is_grabbed = false;
        }
        else
        {
            reference = template.reference;
            color = template.color;
            max_qty = template.max_qty;
            item_description = template.item_description;
            is_grabbed = template.is_grabbed;
        }
    }
}

public enum ItemType
{
    None,
    All,
    Physical, // this item is shown inside a "item" type of ui_slot
    Virtual // same with "file" type of ui_slot
}