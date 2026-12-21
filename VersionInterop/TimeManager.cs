#if HK1578_OR_OLDER
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// ReSharper disable once CheckNamespace
internal static class TimeManager
{
    private static readonly List<TimeControlInstance> instances = [];

    public static float TimeScale
    {
        get => TimeController.GenericTimeScale;
        set
        {
            TimeController.GenericTimeScale = value;
            UpdateTimeScale();
        }
    }

    public sealed class TimeControlInstance
    {
        public enum Type
        {
            Multiplicative,
        }

        private float timeScale;

        public float TimeScale
        {
            get => timeScale;
            set
            {
                timeScale = value;
                UpdateTimeScale();
            }
        }

        public TimeControlInstance(float timeScale, Type type)
        {
            this.timeScale = timeScale;
            instances.Add(this);
            UpdateTimeScale();
        }

        public void Release()
        {
            instances.Remove(this);
            UpdateTimeScale();
        }
    }

    private static void UpdateTimeScale()
    {
        float scale = instances.Aggregate<TimeControlInstance, float>(1, (current, instance) => current * instance.TimeScale);

        Time.timeScale = scale;
    }
}
#endif
