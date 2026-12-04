using System;
using System.IO;
using System.Linq;
using Ayn.Agent;
using Xunit;

namespace Ayn.Tests;

/// <summary>Local "learn about the user" memory: store, update, retrieve, delete, clear, pause and the chat commands.</summary>
public class UserMemoryTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "ayn-user-memory-" + Guid.NewGuid().ToString("N"));
    private string PathFile => Path.Combine(_folder, "user-memory.json");

    public UserMemoryTests()
    {
        Directory.CreateDirectory(_folder);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    [Fact]
    public void Add_StoresAStatedFact_AndListsIt()
    {
        var store = new UserMemoryStore(PathFile);

        var item = store.Add("  prefers   short answers  ");

        Assert.NotNull(item);
        Assert.Equal("prefers short answers", item.Text);
        Assert.Single(store.List());
    }

    [Fact]
    public void Add_IgnoresDuplicatesAndEmptyText()
    {
        var store = new UserMemoryStore(PathFile);
        store.Add("likes tea");

        Assert.Null(store.Add("Likes Tea"));
        Assert.Null(store.Add("   "));
        Assert.Single(store.List());
    }

    [Theory]
    [InlineData("my password is hunter2")]
    [InlineData("my PIN is 4321")]
    [InlineData("card number 4111 1111 1111 1111")]
    [InlineData("email me at someone@example.com")]
    [InlineData("api key sk-abc")]
    public void Add_RefusesSensitiveLookingText(string text)
    {
        var store = new UserMemoryStore(PathFile);

        Assert.Null(store.Add(text));
        Assert.Empty(store.List());
    }

    [Fact]
    public void Add_RefusesTextThatIsTooLong()
    {
        var store = new UserMemoryStore(PathFile);

        Assert.Null(store.Add(new string('a', UserMemoryStore.MaxTextLength + 1)));
    }

    [Fact]
    public void Update_ChangesTheTextAndKeepsTheId()
    {
        var store = new UserMemoryStore(PathFile);
        var item = store.Add("works in marketing");

        var updated = store.Update(item.Id, "works in product");

        Assert.NotNull(updated);
        Assert.Equal(item.Id, updated.Id);
        Assert.Equal("works in product", store.List().Single().Text);
    }

    [Fact]
    public void Update_OfAnUnknownIdChangesNothing()
    {
        var store = new UserMemoryStore(PathFile);
        store.Add("keeps a journal");

        Assert.Null(store.Update("missing", "something else"));
        Assert.Equal("keeps a journal", store.List().Single().Text);
    }

    [Fact]
    public void Delete_RemovesOnlyTheChosenItem()
    {
        var store = new UserMemoryStore(PathFile);
        var keep = store.Add("likes green tea");
        var drop = store.Add("uses Linux at work");

        Assert.True(store.Delete(drop.Id));
        Assert.False(store.Delete(drop.Id));

        Assert.Equal(new[] { keep.Id }, store.List().Select(i => i.Id).ToArray());
    }

    [Fact]
    public void Clear_RemovesEverything_ButKeepsTheLearningSetting()
    {
        var store = new UserMemoryStore(PathFile);
        store.Add("one fact");
        store.Add("two facts");
        store.SetLearningEnabled(false);

        store.Clear();

        Assert.Empty(store.List());
        Assert.False(store.LearningEnabled);
    }

    [Fact]
    public void Pause_StopsLearningAndHidesTheSummary_ButKeepsSavedItems()
    {
        var store = new UserMemoryStore(PathFile);
        store.Add("prefers bullet points");

        store.SetLearningEnabled(false);

        Assert.Null(store.Add("prefers tables"));
        Assert.Null(store.BuildSummary());
        Assert.Single(store.List());
    }

    [Fact]
    public void Summary_ListsSavedItems_WhenLearningIsOn()
    {
        var store = new UserMemoryStore(PathFile);
        store.Add("prefers short answers");
        store.Add("works in the morning");

        var summary = store.BuildSummary();

        Assert.NotNull(summary);
        Assert.Contains("- prefers short answers", summary);
        Assert.Contains("- works in the morning", summary);
    }

    [Fact]
    public void Summary_StaysWithinItsLimit()
    {
        var store = new UserMemoryStore(PathFile);
        for (int i = 0; i < UserMemoryStore.MaxItems; i++)
        {
            store.Add("fact number " + i + " " + new string('x', 200));
        }

        var summary = store.BuildSummary();

        Assert.NotNull(summary);
        Assert.True(summary.Length <= UserMemoryStore.MaxSummaryChars);
    }

    [Fact]
    public void Items_PersistAcrossInstances()
    {
        var first = new UserMemoryStore(PathFile);
        first.Add("likes morning walks");
        first.SetLearningEnabled(false);

        var second = new UserMemoryStore(PathFile);

        Assert.Equal("likes morning walks", second.List().Single().Text);
        Assert.False(second.LearningEnabled);
    }

    [Fact]
    public void UnreadableFile_IsKeptAside_AndTheStoreStartsEmpty()
    {
        File.WriteAllText(PathFile, "{ this is not json");

        var store = new UserMemoryStore(PathFile);

        Assert.Empty(store.List());
        Assert.True(File.Exists(PathFile + ".unreadable"));
    }

    [Fact]
    public void Remember_CommandSavesTheFact()
    {
        var store = new UserMemoryStore(PathFile);

        var handled = UserMemoryIntent.TryHandle(store, "Remember that I prefer short answers", out var reply);

        Assert.True(handled);
        Assert.Equal("I prefer short answers", store.List().Single().Text);
        Assert.Contains("Saved to your memory", reply);
    }

    [Fact]
    public void Remember_WithColon_SavesTheFact()
    {
        var store = new UserMemoryStore(PathFile);

        Assert.True(UserMemoryIntent.TryHandle(store, "remember: my team meets on Mondays", out _));

        Assert.Equal("my team meets on Mondays", store.List().Single().Text);
    }

    [Fact]
    public void Remember_RefusesSensitiveDataAndSaysSo()
    {
        var store = new UserMemoryStore(PathFile);

        Assert.True(UserMemoryIntent.TryHandle(store, "remember that my password is hunter2", out var reply));

        Assert.Empty(store.List());
        Assert.Contains("didn't save", reply);
    }

    [Fact]
    public void Remember_WhenPaused_SaysLearningIsPaused()
    {
        var store = new UserMemoryStore(PathFile);
        store.SetLearningEnabled(false);

        Assert.True(UserMemoryIntent.TryHandle(store, "remember that I like jazz", out var reply));

        Assert.Empty(store.List());
        Assert.Contains("paused", reply);
    }

    [Fact]
    public void Forget_DeletesTheOneMatchingFact()
    {
        var store = new UserMemoryStore(PathFile);
        store.Add("likes jazz music");
        store.Add("works from home");

        Assert.True(UserMemoryIntent.TryHandle(store, "forget that jazz", out var reply));

        Assert.Equal("works from home", store.List().Single().Text);
        Assert.Contains("Deleted", reply);
    }

    [Fact]
    public void Forget_WithAmbiguousMatch_DeletesNothing()
    {
        var store = new UserMemoryStore(PathFile);
        store.Add("likes jazz music");
        store.Add("plays jazz piano");

        Assert.True(UserMemoryIntent.TryHandle(store, "forget jazz", out var reply));

        Assert.Equal(2, store.List().Count);
        Assert.Contains("More than one", reply);
    }

    [Fact]
    public void OrdinaryMessages_AreNotTreatedAsMemoryCommands()
    {
        var store = new UserMemoryStore(PathFile);

        Assert.False(UserMemoryIntent.TryHandle(store, "remember to buy milk", out _));
        Assert.False(UserMemoryIntent.TryHandle(store, "what is the capital of France?", out _));
        Assert.Empty(store.List());
    }
}
