namespace LinkTracker.Bot.StateMachine;

public record State(string Group, string Name)
{
    public override string ToString() => $"{Group}:{Name}";
}
