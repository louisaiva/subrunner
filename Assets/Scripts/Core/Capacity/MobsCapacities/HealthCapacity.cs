
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// HealthCapacity is a capacity that allow any Capable to have some Health and Body colliders.
/// Which means it can take damage and be hurted. It also allows the being to heal and regen life.
/// </summary>

public class HealthCapacity : Capacity
{
    [Header("Health Capacity")]
    [SerializeField] protected float health = 100f;
    [SerializeField] protected int max_health = 100;
    [SerializeField] protected float regen_health = 0f; // en point de life par seconde
    public bool Alive { get { return health > 0f; } }
    public float LifePourcent { get { return health / max_health; } }
    public float Health { get { return health; } }
    public int MaxHealth { get { return max_health; } set { max_health = value; } }
    public float RegenHealth { get { return regen_health; } set { regen_health = value; } }

    [Header("Body Colliders")]

    public List<Collider2D> _health_colliders;
    public List<Collider2D> HealthColliders
    {
        get
        {
            if (_health_colliders == null || _health_colliders.Count == 0)
            {
                _health_colliders = new List<Collider2D>(GetComponentsInChildren<Collider2D>(includeInactive:true));
            }
            return _health_colliders;
        }
    }
    public Collider2D HealthCollider { get { return HealthColliders.Count > 0 ? HealthColliders[0] : null; } }


    [Header("Hurted")]
    [SerializeField] protected string hurted_animation = "hurted";


    [Header("Logs")]
    [SerializeField] protected bool log_taking_dmg = false;

    // EVENTS
    public event Action<float, Force> OnTakeDamage; // damage, knockback
    public event Action<float> OnHeal; // heal amount
    public event Action<CapableData> OnDie;

    // UPDATE
    protected override void UpdateCapacity()
    {
        // on vérifie si le perso est mort
        if (!Alive) { return; }

        // on récupère les inputs
        UpdateBeingEffects();
    }
    protected void UpdateBeingEffects()
    {
        // boiling
        if (Capable.HasEffect(Effect.Boiling))
        {
            // on fait des dégats au being
            TakeDamage(5f * Time.deltaTime);
        }

        // life regen
        if (Capable.HasEffect(Effect.RegenLife) && health < max_health)
        {
            // life += regen_life * Time.deltaTime;
            AddLife(regen_health * Time.deltaTime);
        }

        // Invisible
        if (Capable.HasEffect(Effect.Invisible) && HealthCollider != null)
        {
            // change the body collider to SemiGhosts layer
            HealthCollider.gameObject.layer = LayerMask.NameToLayer("SemiGhosts");
        }
        else if (HealthCollider != null)
        {
            // reset the body collider to Beings layer
            HealthCollider.gameObject.layer = LayerMask.NameToLayer("Beings");
        }

        // Revived after 5 seconds
        if (Capable.HasEffect(Effect.ReviveAfter5Seconds) && Alive && AnimPlayer.IsPlaying("die"))
        {
            AnimPlayer.StopPlaying("die");
        }
    }


    // DAMAGE
    public virtual bool TakeDamage(float damage, Force knockback = null)
    {
        if (!Alive) { return false; }

        // on vérifie si on est invincible
        if (Capable.HasEffect(Effect.Invincible))
        {
            // floating missing text
            FloatingDmgProvider.Instance.AddMissed(transform.position);
            return false;
        }

        // si on est ici on prend des dégats
        health -= damage;
        if (log_taking_dmg) { Debug.Log($"(HealthCapacity - TakeDamage) {name} took {damage} damage, life left: {health}"); }

        // play hurt animation
        Vector2 knockback_inverse_direction = knockback != null ? -1f * knockback.direction : Vector2.zero;
        if (!Capable.HasEffect(Effect.Unstoppable)) { Capable.AnimPlayer.PlayWithOrientation(hurted_animation, knockback_inverse_direction); }
        else if (knockback != null) { knockback.magnitude *= 0.125f; } // reduce knockback magnitude by 8

        // knockback
        if (knockback != null && Capable is Movable movable) { movable.AddForce(knockback); }

        // floating dmg
        FloatingDmgProvider.Instance.AddFloatingDmg(Capable, -1f * damage);

        // trigger OnTakeDamage event
        OnTakeDamage?.Invoke(damage, knockback);
        if (Controller.Capable != null && Controller.Capable == Capable)
        {
            Controller.LazyInstance.OnControllerTookDamage(damage, knockback);
        }

        // check if dead
        if (health <= 0f)
        {
            // if we can't die we come back to max health
            if (Capable.HasEffect(Effect.CantDie)) { health = MaxHealth; return true; } // we can't die
            else if (Capable.HasEffect(Effect.ReviveAfter5Seconds))
            {
                AnimPlayer.Play("die");
                if (reviving_coroutine == null) { reviving_coroutine = StartCoroutine(ReviveAfterSeconds(5f)); }
                return true;
            }

            // trigger OnDie event
            Die();

            // if we are part of the capable system we call CapableSystem.SwitchToCorpse(Capable)
            if (CapableBank.Instance.HasCapable(Capable))
            {
                // CapableSystem.Instance.SwitchToCorpse(Capable);
                CapableEngine.Instance.TurnToItemAsync(Capable, "corpse", "die");
                return true;
            }

            // else we are no part of the capable system (weird)
            health = 0f;
            Debug.LogError($"(HealthCapacity - TakeDamage) {name} died but could not turn to corpse, (loaded : {Capable.Loaded} / id : {Capable.ID})");
        }

        return true;
    }

    // DIE
    public virtual void Die()
    {
        // we emit some xp
        if (TryGetSiblingCapacity(out ExpCapacity exp_capacity))
        {
            exp_capacity.ReleaseXP();
        }

        if (Controller.Capable != null && Controller.Capable == Capable)
        {
            Controller.LazyInstance.OnControllerDied(Capable.data);
        }

        OnDie?.Invoke(Capable.data);
    }


    // HEALING
    public Coroutine reviving_coroutine;
    private IEnumerator ReviveAfterSeconds(float seconds)
    {
        yield return new WaitForSeconds(seconds);
        HealMax();
        reviving_coroutine = null;
    }
    public virtual void AddLife(float life)
    {
        health += life;
        if (health > max_health)
        {
            FloatingDmgProvider.Instance.AddFloatingDmg(Capable, life - (health - max_health)); // floating dmg
            health = max_health;
            return;
        }

        // floating dmg
        FloatingDmgProvider.Instance.AddFloatingDmg(Capable, life);

        // trigger OnHeal event
        OnHeal?.Invoke(life);

        if (Controller.Capable == null) { return; }
        if (Controller.Capable != Capable) { return; }
        Controller.LazyInstance.OnControllerHealed(life);
    }
    public void Heal(int nb_heal = 2)
    {
        // each heal gives 10% of max life
        float heal = max_health * 0.1f * nb_heal;
        AddLife(heal);
    }
    public void HealMax() { AddLife(max_health - health); }

    // GIZMOS
    protected void OnDrawGizmos()
    {
        // on dessine le Collider de life du Being
        if (!HealthCollider) { return; }
        Gizmos.color = Color.green;
        Gizmos.DrawWireCube(HealthCollider.bounds.center, HealthCollider.bounds.size);
    }



    // LOAD / UNLOAD DATA
    public override void LoadData(CapacityData data, CapableData capable_data)
    {
        if (data is not HealthData hdata) { return; }

        // load health
        health = hdata.health;
        max_health = hdata.max_health;
        regen_health = hdata.regen_health;
        hurted_animation = hdata.hurted_animation;

        // load colliders
        foreach (BoxData colldata in hdata.box_colliders)
        {
            _health_colliders.Add(ColliderBank.Instance.LoadCollider(colldata,transform));
        }
        foreach (CircleData colldata in hdata.circle_colliders)
        {
            _health_colliders.Add(ColliderBank.Instance.LoadCollider(colldata,transform));
        }

        // ? is there a reason we load the data at the end ????
        base.LoadData(data, capable_data);

    }
    protected override void FinalizeLoad()
    {
        // we check the effects to revive automatically if we have revive 5 seconds or cant die
        if (!Alive && (Capable.HasEffect(Effect.ReviveAfter5Seconds) || Capable.HasEffect(Effect.CantDie))) { health = max_health; }
    }
    public override void UnloadData()
    {
        // unload colliders
        foreach (Collider2D collider in _health_colliders)
        {
            ColliderBank.Instance.UnloadCollider(collider.gameObject);
        }
        _health_colliders.Clear();
        reviving_coroutine = null;

        // this saves the dynamic health data
        base.UnloadData();
    }

    // SAVE DYNAMIC DATA
    public override void SaveInstanceData()
    {
        base.SaveInstanceData();

        // update the dynamic fields data with the current values of the capacity
        if (this.data == null) { return; }
        if (this.data is not HealthData hdata) { return; }

        hdata.health = health;
        hdata.max_health = max_health;
        hdata.regen_health = regen_health;
    }

    // GET STATIC DATA
    public override CapacityData GetStaticData()
    {
        HealthData static_data = new HealthData(base.GetStaticData())
        {
            health = this.health,
            max_health = this.max_health,
            regen_health = this.regen_health,
            hurted_animation = this.hurted_animation,
            box_colliders = new(),
            circle_colliders = new()
        };

        // we get the health colliders data
        foreach (Collider2D collider in HealthColliders)
        {
            if (collider is BoxCollider2D) { static_data.box_colliders.Add(ColliderBank.GetColliderData(collider) as BoxData); }
            else if (collider is CircleCollider2D) { static_data.circle_colliders.Add(ColliderBank.GetColliderData(collider) as CircleData); }
        }

        return static_data;
    }
}

[Serializable] public class HealthData : CapacityData
{
    // health parameters
    [InstanceData] public float health;
    [InstanceData] public int max_health;
    [InstanceData] public float regen_health;
    [KindData] public string hurted_animation;

    // health colliders
    [KindData] public List<BoxData> box_colliders;
    [KindData] public List<CircleData> circle_colliders;




    // CONSTRUCTOR
    public HealthData(CapacityData parent) : base(parent) { }

    // DUPLICATE
    public override ICapacityData Duplicate()
    {
        return new HealthData(base.Duplicate() as CapacityData)
        {
            health = this.health,
            max_health = this.max_health,
            regen_health = this.regen_health,
            hurted_animation = this.hurted_animation,
            box_colliders = new List<BoxData>(this.box_colliders),
            circle_colliders = new List<CircleData>(this.circle_colliders)
        };
    }

    // GET DETAILS
    public override string GetDetails()
    {
        string details = "";
        details += $"  - health : {health}\n";
        details += $"  - max_health : {max_health}\n";
        details += $"  - regen_health : {regen_health}\n";
        details += $"  - hurted_animation : {hurted_animation}\n";
        details += $"  - health_colliders :\n";
        details += $"     - box_colliders : {(box_colliders != null ? box_colliders.Count.ToString() : "null")}\n";
        details += $"     - circle_colliders : {(circle_colliders != null ? circle_colliders.Count.ToString() : "null")}\n";
        return base.GetDetails() + details;
    }
}