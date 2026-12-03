using System;
using UnityEngine;

public class Health : MonoBehaviour
{
    [SerializeField] private float maxHealth = 10f;
    [SerializeField] float currentHealth;
    public float Current => currentHealth;
    public float Max => maxHealth;
    public event Action<float, float> OnHealthChanged;
    public event Action OnDied;
    public event Action<float, EnemyChase> Damaged;
    bool isDead;
    public float RegenPerSecond;
    float regenBuffer;

    public Func<float> Mitigation;
    public Func<bool> TryRevive;
    float invulnUntil;
    float shield, shieldUntil;
    public float Shield => Time.time < shieldUntil ? shield : 0f;
    public bool IsInvulnerable => Time.time < invulnUntil;

    void Awake() => currentHealth = maxHealth;

    public void TakeDamage(float amount) => TakeDamage(amount, null);

    public void TakeDamage(float amount, EnemyChase source)
    {
        if (isDead) return;
        if (Mitigation != null)
        {
            if (Time.time < invulnUntil) return;
            amount *= Mathf.Max(0f, Mitigation());
        }
        if (Time.time < shieldUntil && shield > 0f)
        {
            float absorbed = Mathf.Min(shield, amount);
            shield -= absorbed;
            amount -= absorbed;
        }
        float newHealth = Mathf.Max(0f, currentHealth - amount);
        if (newHealth <= 0f && TryRevive != null && TryRevive())
        {
            OnHealthChanged?.Invoke(currentHealth, maxHealth);
            Damaged?.Invoke(amount, source);
            return;
        }
        currentHealth = newHealth;
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
        if (amount > 0f) Damaged?.Invoke(amount, source);
        if (currentHealth <= 0f)
        {
            isDead = true;
            OnDied?.Invoke();
        }
    }

    void Update()
    {
        if (isDead || RegenPerSecond <= 0f || currentHealth >= maxHealth) return;
        regenBuffer += RegenPerSecond * Time.deltaTime;
        if (regenBuffer < 0.1f) return;
        float amount = regenBuffer;
        regenBuffer = 0f;
        Heal(amount);
    }

    public void SetMax(float value)
    {
        maxHealth = Mathf.Max(0.1f, value);
        currentHealth = maxHealth;
    }

    public void AddMax(float amount)
    {
        if (isDead) return;
        maxHealth += amount;
        currentHealth += amount;
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
    }

    public void Heal(float amount)
    {
        if (isDead) return;
        currentHealth = Mathf.Min(maxHealth, currentHealth + amount);
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
    }

    public float HealOverflow(float amount)
    {
        if (isDead) return 0f;
        float room = maxHealth - currentHealth;
        float used = Mathf.Min(room, amount);
        currentHealth += used;
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
        return amount - used;
    }

    public void Spend(float amount)
    {
        if (isDead) return;
        currentHealth = Mathf.Max(1f, currentHealth - amount);
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
    }

    public void AddShield(float amount, float seconds)
    {
        if (Time.time >= shieldUntil) shield = 0f;
        shield = Mathf.Min(maxHealth * 0.5f, shield + amount);
        shieldUntil = Time.time + seconds;
    }

    public void GrantInvulnerability(float seconds) => invulnUntil = Mathf.Max(invulnUntil, Time.time + seconds);

    public void SetFraction(float fraction)
    {
        isDead = false;
        currentHealth = Mathf.Clamp(maxHealth * fraction, 1f, maxHealth);
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
    }
}
