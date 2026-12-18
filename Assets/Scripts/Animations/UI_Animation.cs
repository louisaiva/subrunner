using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

public class UI_Animation : MonoBehaviour
{
    public UI_AnimPlayer player;
    public List<string> animations_to_play = new List<string>();
    public float delay_between_animations = 0.5f;
    public bool loop = true;
    public bool unscaled_time = true;
    public UnityEvent OnAnimationDone;
    public UnityEvent OnFirstAnimationDone;
    public UnityEvent OnLastAnimationStarting;

    private void OnEnable()
    {
        player = GetComponent<UI_AnimPlayer>();
        if (player == null) { Debug.LogWarning($"(UI_Animation) {name} has no UI_AnimPlayer component."); return; }

        StartCoroutine(PlayAnimations());
    }
    private IEnumerator PlayAnimations()
    {
        while (true)
        {
            yield return loop_animations();
            if (!loop) { break; }
        }
        OnAnimationDone?.Invoke();
    }
    private IEnumerator loop_animations()
    {
        // foreach (string anim in animations_to_play)
        for (int i=0;i<animations_to_play.Count;i++)
        {
            if (player == null) { yield break; }

            if (i == animations_to_play.Count-1) { OnLastAnimationStarting?.Invoke(); } // last anim is starting

            // checks if we need to make it loop : only if last of animations_to_play
            // bool loop = false;
            // if (animations_to_play.IndexOf(anim) == animations_to_play.Count - 1) { loop = true; }

            // we play the animation
            player.Play(animations_to_play[i], loop_override: false);

            // wait until the animation is over
            while (player.IsPlaying) { yield return null; }
            if (i == 0) { OnFirstAnimationDone?.Invoke(); } // first anim is done
            
            yield return unscaled_time ? new WaitForSecondsRealtime(delay_between_animations) : new WaitForSeconds(delay_between_animations);
        }
    }
}