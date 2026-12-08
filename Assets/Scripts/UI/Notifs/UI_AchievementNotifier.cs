using UnityEngine;

public class UI_AchievementNotifier : MonoBehaviour
{
    public Transform GameSavedAchievement;

    private void Start()
    {
        SaveEngine.OnWorldSaved += on_world_saved;
    }
    void OnDestroy()
    {
        SaveEngine.OnWorldSaved -= on_world_saved;
    }

    private void on_world_saved()
    {
        GameSavedAchievement.gameObject.SetActive(true);
    }
}