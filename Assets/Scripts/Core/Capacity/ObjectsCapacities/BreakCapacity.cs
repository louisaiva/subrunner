using UnityEngine;

public class BreakCapacity : HealthCapacity
{

    // DAMAGE
    public override bool TakeDamage(float damage, Force knockback = null)
    {
        if (!Alive) { return false; }

        // si on est ici on prend des dégats
        health -= damage;

        // knockback
        if (knockback != null && Capable is Movable movable) { movable.AddForce(knockback); }

        // play hurt animation (if we have one)
        if (!string.IsNullOrEmpty(hurted_animation))
        {
            Vector2 knockback_inverse_direction = knockback != null ? -1f * knockback.direction : Vector2.zero;
            Capable.AnimPlayer.PlayWithOrientation(hurted_animation, knockback_inverse_direction);
        }

        if (health > 0f) { return true; } // not dead, but took damage so we return true
        health = 0f;

        // now we can apply the breaking effect ?
        if (Capable is Breakable breakable) { breakable.Break(); }
        return true;
    }
}