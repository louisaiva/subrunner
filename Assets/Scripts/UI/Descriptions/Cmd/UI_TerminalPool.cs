using UnityEngine;

public class UI_TerminalPool : UI_SlottablePool, Scrollable
{
    [SerializeField] private UI_Scroller scroller;
    public UI_Scroller Scroller => scroller;
}