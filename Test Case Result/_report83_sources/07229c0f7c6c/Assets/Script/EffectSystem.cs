public class EffectSystem
{
    private EffectResolver resolver;

    public EffectSystem(EffectResolver resolver)
    {
        this.resolver = resolver;
    }

    public void AddEffect(GameState state, EffectContext effect)
    {
        state.EffectStack.Push(effect);
    }

    public void Resolve(GameState state)
    {
        resolver.ResolveAll(state);
    }
}