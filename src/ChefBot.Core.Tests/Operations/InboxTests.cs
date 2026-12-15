using ChefBot.Contracts;
using ChefBot.Contracts.Messages;
using ChefBot.Operations.Managers;

namespace ChefBot.Core.Tests.Operations;

public class InboxTests
{
    private static readonly NewAccount Jamie = new("Jamie", "Jamie H", "correct horse battery");

    private static async Task<(NotificationManager Notifications, TestCore Core, Guid UserId)> SignedInAsync()
    {
        var core = new TestCore();
        var admin = await core.AccountManager().CreateFirstAdminAsync(Jamie, default);
        core.Messages.Published.Clear();
        return (core.NotificationManager(), core, admin.User.Id);
    }

    [Test]
    public async Task A_note_is_kept_unread_with_the_newest_first()
    {
        var (notifications, core, me) = await SignedInAsync();
        await notifications.AddInboxNoteAsync(me, new InboxNoteRequest("  Recipe saved.  "), default);
        core.Clock.Now = core.Clock.Now.AddMinutes(1);
        var inbox = await notifications.AddInboxNoteAsync(me, new InboxNoteRequest("Photo added."), default);

        await Assert.That(string.Join(", ", inbox.Entries.Select(entry => entry.Text))).IsEqualTo("Photo added., Recipe saved.");
        await Assert.That(inbox.Unread).IsEqualTo(2);
        await Assert.That(inbox.Entries[0].Source).IsEqualTo(InboxSource.Page);
        await Assert.That(core.Messages.Published.OfType<InboxChanged>().Count()).IsEqualTo(2);
    }

    [Test]
    public async Task Only_the_newest_messages_are_kept()
    {
        var (notifications, core, me) = await SignedInAsync();
        for (var i = 0; i < NotificationManager.InboxSize + 3; i++)
        {
            core.Clock.Now = core.Clock.Now.AddSeconds(1);
            await notifications.AddInboxNoteAsync(me, new InboxNoteRequest($"Note {i}"), default);
        }

        var inbox = await notifications.GetInboxAsync(me, default);
        await Assert.That(inbox.Entries.Count).IsEqualTo(NotificationManager.InboxSize);
        await Assert.That(inbox.Entries[^1].Text).IsEqualTo("Note 3");
    }

    [Test]
    public async Task Opening_the_inbox_reads_everything_and_clearing_empties_it()
    {
        var (notifications, _, me) = await SignedInAsync();
        await notifications.AddInboxNoteAsync(me, new InboxNoteRequest("Recipe saved."), default);

        var read = await notifications.MarkInboxReadAsync(me, default);
        await Assert.That(read.Unread).IsEqualTo(0);
        await Assert.That(read.Entries.Single().Read).IsTrue();

        var cleared = await notifications.ClearInboxAsync(me, default);
        await Assert.That(cleared.Entries).IsEmpty();
        await Assert.That((await notifications.GetInboxAsync(me, default)).Entries).IsEmpty();
    }

    [Test]
    [Arguments("   ")]
    [Arguments(null)]
    public async Task A_blank_note_is_refused(string? text)
    {
        var (notifications, _, me) = await SignedInAsync();
        await Assert.That(await TestData.Caught<RuleViolationException>(() => notifications.AddInboxNoteAsync(me, new InboxNoteRequest(text!), default))).IsNotNull();
    }

    [Test]
    public async Task A_note_that_is_too_long_is_refused()
    {
        var (notifications, _, me) = await SignedInAsync();
        var text = new string('a', 501);
        await Assert.That(await TestData.Caught<RuleViolationException>(() => notifications.AddInboxNoteAsync(me, new InboxNoteRequest(text), default))).IsNotNull();
    }

    [Test]
    public async Task A_scheduled_plan_reaches_everyone_once()
    {
        var (notifications, core, me) = await SignedInAsync();
        var invite = await core.AccountManager().CreateInviteAsync(me, default);
        var sam = await core.AccountManager().AcceptInviteAsync(new AcceptInviteRequest(invite.Token, "sam", "Sam", "another long password"), default);
        var messageId = Guid.NewGuid();

        await notifications.AnnouncePlanStagedAsync(new PlanStaged(Guid.NewGuid(), "schedule"), messageId, default);
        await notifications.AnnouncePlanStagedAsync(new PlanStaged(Guid.NewGuid(), "schedule"), messageId, default);

        await Assert.That((await notifications.GetInboxAsync(me, default)).Unread).IsEqualTo(1);
        await Assert.That((await notifications.GetInboxAsync(sam.User.Id, default)).Entries.Single().Source).IsEqualTo(InboxSource.Plan);
    }

    [Test]
    public async Task A_plan_staged_by_a_person_is_not_announced()
    {
        var (notifications, core, me) = await SignedInAsync();
        await notifications.AnnouncePlanStagedAsync(new PlanStaged(Guid.NewGuid(), "manual"), Guid.NewGuid(), default);

        await Assert.That((await notifications.GetInboxAsync(me, default)).Entries).IsEmpty();
        await Assert.That(core.Messages.Published.OfType<InboxChanged>()).IsEmpty();
    }

    [Test]
    public async Task Removing_a_person_empties_their_inbox()
    {
        var (notifications, core, me) = await SignedInAsync();
        var invite = await core.AccountManager().CreateInviteAsync(me, default);
        var sam = await core.AccountManager().AcceptInviteAsync(new AcceptInviteRequest(invite.Token, "sam", "Sam", "another long password"), default);
        await notifications.AddInboxNoteAsync(sam.User.Id, new InboxNoteRequest("Recipe saved."), default);

        await core.AccountManager().RemoveUserAsync(sam.User.Id, me, default);

        await Assert.That(core.Inbox.Rows).IsEmpty();
    }
}
