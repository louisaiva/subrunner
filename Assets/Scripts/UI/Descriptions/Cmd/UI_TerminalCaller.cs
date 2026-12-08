using UnityEngine;

public class UI_TerminalCaller : MonoBehaviour
{
    private UI_Terminal terminal => GetComponentInParent<UI_Terminal>();
    public void ClearTerminal()
    {
        terminal.Clear();
    }
    public void DebugCapableBank()
    {
        terminal.Write(CapableBank.Instance.DebugBankDetails(), "[dev] > capable_bank --details");
    }
    public void DebugCapacityBank()
    {
        terminal.Write(CapacityBank.Instance.DebugBankDetails(), "[dev] > capacity_bank --details");
    }
    public void DebugGameInfo()
    {
        terminal.Write(AppManager.Instance.GetFullVersion(), "[dev] > game --version");
    }
}