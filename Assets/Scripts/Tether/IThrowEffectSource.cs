namespace BilliardSling
{
    /// <summary>
    /// Implemented by a component on a grabbable object (next to its <see cref="IGrabbable"/>) to say
    /// which <see cref="IThrowEffect"/> it gets when thrown fast. No source = no effect.
    /// </summary>
    public interface IThrowEffectSource
    {
        IThrowEffect ThrowEffect { get; }
    }
}
