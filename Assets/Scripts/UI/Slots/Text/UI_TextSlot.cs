using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

public class UI_TextSlot : UI_ImageSlot, Colorant
{

    [Header("Colors")]
    public Color hovered_text_color;
    public Color HoverColor => hovered_text_color;

    [Header("Colorers")]
    public List<UI_Colorer> colorers = new List<UI_Colorer>();
    public List<UI_Colorer> Colorers => colorers;

    // POINTER HANDLER
    public override void OnPointerEnter(PointerEventData eventData)
    {
        base.OnPointerEnter(eventData);

        // we color all colorers
        for (int i = 0; i < colorers.Count; i++) { colorers[i].ApplyColor(hovered_text_color); }
    }
    public override void OnPointerExit(PointerEventData eventData)
    {
        base.OnPointerExit(eventData);

        // we color all colorers
        for (int i = 0; i < colorers.Count; i++) { colorers[i].RevertColor(); }
    }

    public void SetColors(Color base_color, Color clicked_color)
    {
        hovered_text_color = clicked_color;

        // we color all colorers
        if (!Hovered) { return; } // no need to update colorers if not hovered since colorers handle their own reset color
        for (int i = 0; i < colorers.Count; i++) { colorers[i].ApplyColor(hovered_text_color); }
    }
}