using System;

// https://github.com/tukasa0001/TownOfHost/blob/main/Modules/OptionItems/ValueRule.cs
namespace HoryTweaks
{
    public abstract class ValueRule<T>
    {
        public T MinValue { get; protected set; }
        public T MaxValue { get; protected set; }
        public T Step { get; protected set; }

        private readonly int count;

        protected ValueRule(T minValue, T maxValue, T step, int count)
        {
            if (count < 1) throw new ArgumentOutOfRangeException(nameof(count));
            MinValue = minValue;
            MaxValue = maxValue;
            Step = step;
            this.count = count;
        }

        internal bool ContainsIndex(int value) => (uint)value < (uint)count;

        public int RepeatIndex(int value)
        {
            if (ContainsIndex(value)) return value;
            int remainder = value % count;
            return remainder < 0 ? remainder + count : remainder;
        }

        public abstract T GetValueByIndex(int index);
        protected int Nearest(double index) => double.IsNaN(index) ? 0 : (int)Math.Clamp(Math.Round(index), 0, count - 1);
        public abstract int GetNearestIndex(T num);
    }

    public class IntegerValueRule : ValueRule<int>
    {
        public IntegerValueRule(int minValue, int maxValue, int step)
        : base(minValue, maxValue, step, step > 0 && maxValue >= minValue
            ? checked((int)(((long)maxValue - minValue) / step + 1)) : 0) { }
        public IntegerValueRule((int, int, int) tuple)
        : this(tuple.Item1, tuple.Item2, tuple.Item3) { }

        public static implicit operator IntegerValueRule((int, int, int) tuple)
            => new(tuple);

        public override int GetValueByIndex(int index)
            => RepeatIndex(index) * Step + MinValue;

        public override int GetNearestIndex(int num) => Nearest(((double)num - MinValue) / Step);
    }

    public class FloatValueRule : ValueRule<float>
    {
        public FloatValueRule(float minValue, float maxValue, float step)
        : base(minValue, maxValue, step, step > 0 && maxValue >= minValue
            ? checked((int)MathF.Floor(MathF.BitIncrement((maxValue - minValue) / step)) + 1) : 0) { }
        public FloatValueRule((float, float, float) tuple)
        : this(tuple.Item1, tuple.Item2, tuple.Item3) { }

        public static implicit operator FloatValueRule((float, float, float) tuple)
            => new(tuple);

        public override float GetValueByIndex(int index)
            => RepeatIndex(index) * Step + MinValue;

        public override int GetNearestIndex(float num) => Nearest((num - MinValue) / Step);
    }
}