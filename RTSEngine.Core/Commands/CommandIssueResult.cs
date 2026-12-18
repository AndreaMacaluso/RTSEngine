namespace RTSEngine.Core.Commands;

/// <summary>
/// Outcome of issuing a command through <see cref="CommandIssuer"/>.
/// Accepted means the command entered the queue and will be processed
/// on the next tick; rejected means it was refused before entering the
/// queue, and <paramref name="Reason"/> says why (an immediate answer
/// the UI can show, without waiting for a tick). A command accepted
/// here can still be refused at processing time if game state changed
/// in between - that path keeps publishing the CommandRejected event,
/// so the two channels do not overlap: this one is the pre-check, the
/// event is the authority.
/// </summary>
/// <param name="Accepted">True when the command was enqueued.</param>
/// <param name="Reason">Rejection reason; <see cref="CommandRejectReason.None"/> when accepted.</param>
public readonly record struct CommandIssueResult(
    bool Accepted,
    CommandRejectReason Reason)
{
    public static CommandIssueResult Ok()
        => new(true, CommandRejectReason.None);

    public static CommandIssueResult Rejected(CommandRejectReason reason)
        => new(false, reason);
}
