namespace LinkTracker.Bot.StateMachine;

public record UserStateEntry(State CurrentState, Dictionary<string, string> Data);
