using System;
using UnityEngine;
using TheWayBack.Core;
using TheWayBack.Interaction;

namespace TheWayOut.Jack.Survival
{
    /// <summary>
    /// Jack's health, food and water, each 0 to 100. Food and water run down while the player has control,
    /// and health recovers slowly when he is fed and watered, or drains when one of them is empty.
    ///
    /// Saving: the values live in <see cref="StoryState"/> counters (<c>survival.health</c>, <c>survival.food</c>,
    /// <c>survival.water</c>, in hundredths of a percent), so the existing save system carries them with no new format.
    /// Health at zero is death: <see cref="Died"/> fires with a <see cref="DeathCause"/>.
    /// If a save is loaded the counters change under us and the next tick adopts them.
    /// </summary>
    public class SurvivalStats : MonoBehaviour
    {
        public const string HealthKey = "survival.health", FoodKey = "survival.food", WaterKey = "survival.water", InitFlag = "survival.init";

        [Header("Start (percent)")]
        [SerializeField] private float startHealth = 100f;
        [SerializeField] private float startFood = 62f;
        [SerializeField] private float startWater = 48f;

        [Header("Rates (percent per second of play)")]
        [SerializeField] private float foodDrain = 0.035f;     // empty in about 48 minutes
        [SerializeField] private float waterDrain = 0.055f;    // empty in about 30 minutes
        [SerializeField] private float healthRegen = 0.12f;
        [SerializeField, Tooltip("Health lost per second while water is empty: dead from full health in about 6 minutes.")]
        private float thirstDamage = 0.28f;
        [SerializeField, Tooltip("Health lost per second while food is empty: dead from full health in about 14 minutes.")]
        private float hungerDamage = 0.12f;

        private float _health, _food, _water;
        private int _lastHealth, _lastFood, _lastWater;
        private float _nextWrite;
        private bool _warnedFood, _warnedWater;
        private DeathCause _lastDamage = DeathCause.Hunger;

        public static SurvivalStats Instance { get; private set; }

        public float Health => _health;
        public float Food => _food;
        public float Water => _water;

        /// <summary>True once health has reached zero. Nothing ticks after that.</summary>
        public bool IsDead { get; private set; }

        /// <summary>Raised once when Jack dies, with the cause. <see cref="DeathScreen"/> listens to this.</summary>
        public event Action<DeathCause> Died;

        /// <summary>
        /// Kills Jack outright (or hurts him, if <paramref name="damage"/> is below his health) from outside the survival
        /// system, e.g. a future captor or hazard: <c>SurvivalStats.Instance.Hurt(100f, DeathCause.Killed("..."))</c>.
        /// </summary>
        public void Hurt(float damage, DeathCause cause)
        {
            if (IsDead) return;
            _health = Mathf.Max(0f, _health - damage);
            _lastDamage = cause;
            if (_health <= 0f) Die();
            else { Write(); Changed?.Invoke(); }
        }

        /// <summary>Raised after any value changed noticeably (about every second, and immediately after eating/drinking).</summary>
        public event Action Changed;

        private void Awake()
        {
            Instance = this;
            Load();
        }

        private void OnDestroy()
        {
            Write();
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (IsDead) return;
            var story = Services.Get<StoryState>();
            if (story == null) return;

            // A save was loaded (or the counters were changed from outside): take the stored values.
            if (story.GetCounter(HealthKey) != _lastHealth || story.GetCounter(FoodKey) != _lastFood || story.GetCounter(WaterKey) != _lastWater)
            {
                Load();
            }

            // Time only passes while the player is in control (not in dialogue, cinematics, the backpack or the pause menu).
            if (!ControlLocks.IsLocked && Time.timeScale > 0f)
            {
                float dt = Time.deltaTime;
                _food = Mathf.Max(0f, _food - foodDrain * dt);
                _water = Mathf.Max(0f, _water - waterDrain * dt);

                if (_water <= 0f || _food <= 0f)
                {
                    // Thirst is the faster killer, so it takes the blame when both are empty.
                    float damage = (_water <= 0f ? thirstDamage : 0f) + (_food <= 0f ? hungerDamage : 0f);
                    _lastDamage = _water <= 0f ? DeathCause.Thirst : DeathCause.Hunger;
                    _health = Mathf.Max(0f, _health - damage * dt);
                    if (_health <= 0f) { Die(); return; }
                }
                else if (_food > 25f && _water > 25f)
                    _health = Mathf.Min(100f, _health + healthRegen * dt);

                Warn();
            }

            if (Time.unscaledTime >= _nextWrite)
            {
                _nextWrite = Time.unscaledTime + 1f;
                Write();
                Changed?.Invoke();
            }
        }

        /// <summary>Applies an item's food/water/health to the bars. Does not remove the item from the backpack.</summary>
        public void Apply(ItemDefinition item)
        {
            if (item == null) return;
            _food = Mathf.Clamp(_food + item.Food, 0f, 100f);
            _water = Mathf.Clamp(_water + item.Water, 0f, 100f);
            _health = Mathf.Clamp(_health + item.Health, 0f, 100f);
            if (_food > 30f) _warnedFood = false;
            if (_water > 30f) _warnedWater = false;
            Write();
            Changed?.Invoke();
        }

        private void Die()
        {
            IsDead = true;
            _health = 0f;
            Write();
            Changed?.Invoke();
            Died?.Invoke(_lastDamage);
        }

        private void Warn()
        {
            if (!_warnedFood && _food < 12f)
            {
                _warnedFood = true;
                EventBus<HintRequested>.Raise(new HintRequested("My stomach is cramping. I need to eat.", 4f));
            }
            if (!_warnedWater && _water < 12f)
            {
                _warnedWater = true;
                EventBus<HintRequested>.Raise(new HintRequested("My mouth is dry. I need water.", 4f));
            }
        }

        private void Load()
        {
            var story = Services.Get<StoryState>();
            if (story == null)
            {
                _health = startHealth; _food = startFood; _water = startWater;
                return;
            }

            if (!story.HasFlag(InitFlag))
            {
                _health = startHealth; _food = startFood; _water = startWater;
                story.SetFlag(InitFlag);
                Write();
                return;
            }

            _health = story.GetCounter(HealthKey) / 100f;
            _food = story.GetCounter(FoodKey) / 100f;
            _water = story.GetCounter(WaterKey) / 100f;
            _lastHealth = story.GetCounter(HealthKey);
            _lastFood = story.GetCounter(FoodKey);
            _lastWater = story.GetCounter(WaterKey);
            Changed?.Invoke();
        }

        private void Write()
        {
            var story = Services.Get<StoryState>();
            if (story == null) return;
            _lastHealth = Mathf.RoundToInt(_health * 100f);
            _lastFood = Mathf.RoundToInt(_food * 100f);
            _lastWater = Mathf.RoundToInt(_water * 100f);
            story.SetCounter(HealthKey, _lastHealth);
            story.SetCounter(FoodKey, _lastFood);
            story.SetCounter(WaterKey, _lastWater);
        }
    }
}
