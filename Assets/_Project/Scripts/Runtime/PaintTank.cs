using System;
using UnityEngine;

namespace AWWC.Painting
{
    /// <summary>How much paint the player carries, measured in m² of coverage.</summary>
    public class PaintTank : MonoBehaviour
    {
        [Tooltip("Tank size in m² of paint.")]
        [Min(1f)] public float capacity = 30f;

        [Tooltip("Start with a full tank.")]
        public bool startFull = true;

        [Tooltip("Never run out (handy while testing).")]
        public bool infinite;

        public float Current { get; private set; }
        public float Fraction => capacity > 0f ? Current / capacity : 0f;
        public bool IsEmpty => !infinite && Current <= 0f;

        public event Action Changed;
        public event Action Emptied;
        public event Action Refilled;

        void Awake() => Current = startFull ? capacity : 0f;

        public void Consume(float amount)
        {
            if (infinite || amount <= 0f || Current <= 0f) return;
            Current = Mathf.Max(0f, Current - amount);
            Changed?.Invoke();
            if (Current <= 0f) Emptied?.Invoke();
        }

        /// <summary>Changes the tank size. A bigger tank comes with the extra paint already in it.</summary>
        public void SetCapacity(float newCapacity)
        {
            newCapacity = Mathf.Max(1f, newCapacity);
            if (Mathf.Approximately(newCapacity, capacity)) return;
            float extra = newCapacity - capacity;
            capacity = newCapacity;
            Current = Mathf.Clamp(Current + Mathf.Max(0f, extra), 0f, capacity);
            Changed?.Invoke();
        }

        /// <summary>Sets the paint level from a save (no refill or empty events).</summary>
        public void Restore(float current)
        {
            Current = Mathf.Clamp(current, 0f, capacity);
            Changed?.Invoke();
        }

        public void RefillFull()
        {
            Current = capacity;
            Changed?.Invoke();
            Refilled?.Invoke();
        }
    }
}
