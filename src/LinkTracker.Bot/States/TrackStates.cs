using LinkTracker.Bot.StateMachine;

namespace LinkTracker.Bot.States;

public static class TrackStates
{
    public static readonly State WaitingForLink = new("Track", "WaitingForLink");
    public static readonly State WaitingForTags = new("Track", "WaitingForTags");
}
