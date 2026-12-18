using System;
using System.Collections.Generic;

[Serializable] public class InventoryData : DataHolder
{
    [KindData, InstanceData] public List<ItemPoolData> item_pools_data;
    public int PoolsCount
    {
        get
        {
            if (item_pools_data == null)  { return 0; }
            return item_pools_data.Count;
        }
    }
    [KindData] public ItemType item_type;
    public int ItemsCount()
    {
        int count = 0;
        for (int i=0; i<item_pools_data.Count; i++)
        {
            for (int j=0; j<item_pools_data[i].stacks_data.Count; j++)
            {
                count += item_pools_data[i].stacks_data[j].items_ids.Count;
            }
        }
        return count;
    }
    public bool AddItem(ItemData item_data)
    {
        if (item_data == null) { return false; }
        string item_id = item_data.id;
        for (int i=0; i<item_pools_data.Count; i++)
        {
            ItemPoolData data = item_pools_data[i];
            if (ItemPool.AddItemToPoolData(ref data, item_id, item_data.reference))
            {
                return true;
            }
        }
        return false;
    }

    public List<string> GetAllItemsIds()
    {
        List<string> items_ids = new List<string>();
        for (int i=0; i<item_pools_data.Count; i++)
        {
            for (int j=0; j<item_pools_data[i].stacks_data.Count; j++)
            {
                items_ids.AddRange(item_pools_data[i].stacks_data[j].items_ids);
            }
        }
        return items_ids;
    }

    // DUPLICATE
    public InventoryData Duplicate()
    {
        InventoryData new_data = new InventoryData
        {
            item_pools_data = new List<ItemPoolData>(),
            item_type = item_type
        };
        for (int i=0; i<item_pools_data.Count; i++)
        {
            new_data.item_pools_data.Add(item_pools_data[i].Duplicate());
        }
        return new_data;
    }

    // GET DETAILS
    public string GetDetails()
    {
        string details = $"inventory : {item_pools_data.Count} item pools\n";
        details += $"    - item type : {item_type}\n";
        for (int i=0; i<item_pools_data.Count; i++)
        {
            details += item_pools_data[i].GetDetails();
        }
        return details;
    }
}

[Serializable] public class ItemPoolData : DataHolder
{
    [KindData] public ItemType item_type;
    [InstanceData] public List<ItemStackData> stacks_data;
    [KindData] public string pool_id;
    [KindData] public int max_stacks;
    [KindData] public int min_stacks;
    [KindData] public bool scalable;
    [KindData] public string item_rule;

    // DUPLICATE
    public ItemPoolData Duplicate()
    {
        ItemPoolData new_data = new ItemPoolData
        {
            pool_id = pool_id,
            item_type = item_type,
            max_stacks = max_stacks,
            min_stacks = min_stacks,
            scalable = scalable,
            item_rule = item_rule,
            stacks_data = new List<ItemStackData>()
        };
        for (int i=0; i<stacks_data.Count; i++)
        {
            new_data.stacks_data.Add(stacks_data[i].Duplicate());
        }
        return new_data;
    }

    // DETAILS
    public string GetDetails()
    {
        // count all items
        string details = "    - item pool : " + pool_id + $" ({stacks_data.Count} stacks for item rule '{item_rule}')\n";
        for (int i = 0; i < stacks_data.Count; i++)
        {
            string item_ref = "";
            if (stacks_data[i] != null && stacks_data[i].items_ids.Count > 0)
            {
                item_ref = stacks_data[i].items_ids[0].GetPrefix() + " : " + string.Join(" ; ", stacks_data[i].items_ids);
            }
            details += $"        - {stacks_data[i].items_ids.Count} {item_ref}\n";
        }
        return details;
    }

}

[Serializable] public class ItemStackData
{
    [InstanceData] public string item_ref;
    [InstanceData] public List<string> items_ids;
    [RuntimeOnly] public int Count => items_ids?.Count ?? 0;

    public void SetWorldIDs(List<string> ids)
    {
        if (ids.Count == 0) { return; }
        items_ids = ids;
        item_ref = ids[0].GetPrefix();
    }
    public ItemStackData Duplicate()
    {
        return new ItemStackData
        {
            item_ref = item_ref,
            items_ids = new List<string>(items_ids)
        };
    }
}
