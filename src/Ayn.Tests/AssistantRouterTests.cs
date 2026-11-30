using WindowsBuddy.Extras.AiModels;
using Xunit;

namespace Ayn.Tests;

/// <summary>Tool routing for the voice assistant: which request goes to which tool.</summary>
public class AssistantRouterTests
{
    [Theory]
    [InlineData("Do I have any unread email?", AssistantIntent.UnreadMail)]
    [InlineData("check my inbox", AssistantIntent.UnreadMail)]
    [InlineData("আমার নতুন ইমেইল আছে?", AssistantIntent.UnreadMail)]
    [InlineData("What is on my calendar today?", AssistantIntent.TodayEvents)]
    [InlineData("Do I have a meeting later?", AssistantIntent.TodayEvents)]
    [InlineData("What are my open tasks?", AssistantIntent.OpenTasks)]
    [InlineData("আমার টাস্ক কী কী?", AssistantIntent.OpenTasks)]
    [InlineData("add task buy milk", AssistantIntent.AddTask)]
    [InlineData("Add todo call the bank", AssistantIntent.AddTask)]
    [InlineData("What is a good first step to plan my day?", AssistantIntent.Chat)]
    [InlineData("", AssistantIntent.Chat)]
    public void Route_ChoosesTheRightTool(string text, AssistantIntent expected)
    {
        Assert.Equal(expected, AssistantRouter.Route(text));
    }

    [Fact]
    public void TaskTitle_ReturnsTheTextAfterTheCommand()
    {
        Assert.Equal("buy milk", AssistantRouter.TaskTitle("Add task buy milk"));
        Assert.Equal("call the bank", AssistantRouter.TaskTitle("add todo call the bank"));
    }

    [Fact]
    public void TaskTitle_IsNullForOtherText()
    {
        Assert.Null(AssistantRouter.TaskTitle("what are my tasks"));
    }

    [Fact]
    public void AddTask_WithoutTitle_AsksForOne()
    {
        Assert.Equal("Say the task after 'add task'.", AssistantTools.AddTask(null));
    }
}
