using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class UI_SlotAnimator : MonoBehaviour
{
    public Image image;
    [SerializeField] public bool use_unscaled_time = false;
    public string current_anim = "";
    private UI_SlotAnim anim = null;
    public List<UI_SlotAnim> anims;

    [SerializeField] private int current_frame = 0;
    [SerializeField] private float base_delay = 100f; // 100 milli --> 0.1s
    [SerializeField] private float counter = 0f;

    // PLAY
    public void Play(string anim_name)
    {
        if (!try_get_anim(anim_name, out UI_SlotAnim new_anim)) { return; }
        current_frame = 0;
        counter = 0f;
        this.anim = new_anim;
        this.current_anim = anim_name;
    }
    private bool try_get_anim(string anim_name, out UI_SlotAnim new_anim)
    {
        foreach (UI_SlotAnim anim in anims)
        {
            if (anim.name != anim_name) { continue; }
            new_anim = anim;
            return true;
        }
        new_anim = null;
        return false;
    }

    // update
    private void Update()
    {
        if (string.IsNullOrEmpty(current_anim)) { return; }

        counter -= (use_unscaled_time ? Time.unscaledDeltaTime : Time.deltaTime) * 1000f;
        if (counter > 0) { return; }

        // we need to change frame !
        switch_to_next_frame(ref current_frame, anim, image);
        counter = base_delay / anim.get_speed_on_frame(current_frame);
    }
    private int switch_to_next_frame(ref int frame, UI_SlotAnim anim, Image image)
    {
        frame++;
        if (frame >= anim.sprites.Count) { frame = 0; }

        // we make the image take new sprite
        image.sprite = anim.sprites[frame];
        return frame;
    }
}

[Serializable] public class UI_SlotAnim
{
    public string name = "";
    public List<Sprite> sprites = new List<Sprite>();
    [Range(0.001f, 10f)] public float speed = 1f;
    public List<CustomSpriteSpeed> custom_speed = new List<CustomSpriteSpeed>();

    public float get_speed_on_frame(int frame)
    {
        foreach (CustomSpriteSpeed css in custom_speed)
        {
            if (css.index_of_sprite == frame) { return css.speed_multiplier * speed; }
        }
        return speed;
    }
}

[Serializable] public class CustomSpriteSpeed
{
    public int index_of_sprite = 0;
    [Range(0.001f, 10f)] public float speed_multiplier = 1f;


}