using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class UI_Terminal : MonoBehaviour
{
    public Transform lines_parent;
    public GameObject line_prefab;
    private List<GameObject> lines = new List<GameObject>();

    public void Write(string debug, string command= "[dev] > no command")
    {
        // add the command
        add_line(command);

        // and show the debug
        if (string.IsNullOrEmpty(debug)) { debug = ""; }
        List<string> lines = debug.Split("\n").ToList();
        lines.Reverse();

        bool characters_found = false;
        foreach (string line in lines)
        {
            if (!characters_found && string.IsNullOrEmpty(line)) { continue; } // filter \ns at the end of the debug string
            characters_found = true;
            add_line(line, prefix:"  ");
        }
    }
    private void add_line(string line, string prefix = "")
    {
        GameObject go = Instantiate(line_prefab,lines_parent);
        go.transform.SetAsFirstSibling();

        TextMeshProUGUI text = go.transform.GetComponentInChildren<TextMeshProUGUI>();
        text.text = prefix + line;
        if (text.preferredHeight > 150f)
        {
            int portions = Mathf.CeilToInt(text.preferredHeight / 150f);
            RectTransform rect = go.GetComponent<RectTransform>();
            // Debug.Log("Setting size for " + portions + " portions : " + (base_prefab_height * portions) + ". Actual size is " + rect.sizeDelta);
            rect.sizeDelta = new Vector2(rect.sizeDelta.x, rect.sizeDelta.y * portions + 10f);
        }
        lines.Add(go);
    }

    public void Clear()
    {
        foreach (GameObject line in lines) { Destroy(line); }
        lines.Clear();
    }
}