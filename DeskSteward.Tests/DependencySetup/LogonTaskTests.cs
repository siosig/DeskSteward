using System.IO;
using System.Xml.Linq;
using DeskSteward.DependencySetup;

namespace DeskSteward.Tests.DependencySetup;

public sealed class LogonTaskTests
{
    private const string UserSid = "S-1-5-21-1-2-3-1001";
    private const string OtherSid = "S-1-5-21-1-2-3-1002";
    private const string SystemSid = "S-1-5-18";
    private const string Executable = @"C:\Program Files\LibreHardwareMonitor\LibreHardwareMonitor.exe";

    private static readonly XNamespace Ns = "http://schemas.microsoft.com/windows/2004/02/mit/task";

    private static readonly SessionUser Interactive =
        new(UserSid, @"PC\alice", @"C:\Users\alice", TaskAccount.InteractiveUser);

    private static readonly SessionUser Standard = Interactive with { TaskAccount = TaskAccount.LocalSystem };

    // Shape of the task LibreHardwareMonitor registers itself: an unrestricted LogonTrigger and PT0S.
    private static XDocument LhmTask(string principal = UserSid) => XDocument.Parse($"""
        <Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
          <RegistrationInfo><Description>Starts LibreHardwareMonitor on Windows startup.</Description></RegistrationInfo>
          <Triggers><LogonTrigger><Enabled>true</Enabled></LogonTrigger></Triggers>
          <Principals>
            <Principal id="Author">
              <UserId>{principal}</UserId>
              <LogonType>InteractiveToken</LogonType>
              <RunLevel>HighestAvailable</RunLevel>
            </Principal>
          </Principals>
          <Settings>
            <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
            <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
            <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
            <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
            <Priority>7</Priority>
          </Settings>
          <Actions Context="Author">
            <Exec><Command>{Executable}</Command></Exec>
          </Actions>
        </Task>
        """);

    private static XElement Element(XDocument task, string name) => task.Descendants(Ns + name).Single();

    [Fact]
    public void Meets_TaskRegisteredByLhm_ReturnsTrue() =>
        Assert.True(LogonTask.Meets(LhmTask(), Interactive, Executable));

    [Theory]
    [InlineData("ExecutionTimeLimit")]
    [InlineData("DisallowStartIfOnBatteries")]
    [InlineData("StopIfGoingOnBatteries")]
    [InlineData("RunLevel")]
    public void Meets_ElementLeftToDefault_ReturnsFalse(string name)
    {
        var task = LhmTask();
        Element(task, name).Remove();

        Assert.False(LogonTask.Meets(task, Interactive, Executable));
        Assert.True(LogonTask.Meets(LogonTask.WithRequired(task, Interactive, Executable), Interactive, Executable));
    }

    [Fact]
    public void Meets_DisabledTaskOrTrigger_ReturnsFalse()
    {
        var disabledTrigger = LhmTask();
        Element(disabledTrigger, "Enabled").Value = "false";
        var disabledTask = LhmTask();
        Element(disabledTask, "Settings").Add(new XElement(Ns + "Enabled", "false"));

        foreach (var task in new[] { disabledTrigger, disabledTask })
        {
            Assert.False(LogonTask.Meets(task, Interactive, Executable));
            Assert.True(LogonTask.Meets(LogonTask.WithRequired(task, Interactive, Executable), Interactive, Executable));
        }
    }

    [Theory]
    [InlineData(UserSid, true)]
    [InlineData(@"pc\ALICE", true)]
    [InlineData(OtherSid, false)]
    public void Meets_TriggerUser_MatchesOnlyTargetUser(string userId, bool expected)
    {
        var task = LhmTask();
        Element(task, "LogonTrigger").Add(new XElement(Ns + "UserId", userId));

        Assert.Equal(expected, LogonTask.Meets(task, Interactive, Executable));
    }

    [Fact]
    public void Meets_QuotedCommandWithVariableAndOtherCase_ReturnsTrue()
    {
        var task = LhmTask();
        Element(task, "Command").Value = "\"%SystemRoot%\\LHM\\lhm.EXE\"";
        var expected = Path.Combine(Environment.GetEnvironmentVariable("SystemRoot")!, "lhm", "lhm.exe");

        Assert.True(LogonTask.Meets(task, Interactive, expected));
        Assert.Equal(expected, LogonTask.GetExecutablePath(task), ignoreCase: true);
    }

    [Fact]
    public void GetExecutablePath_NoExecAction_ReturnsNull()
    {
        var task = LhmTask();
        Element(task, "Exec").Remove();

        Assert.Null(LogonTask.GetExecutablePath(task));
    }

    [Theory]
    [InlineData(false, UserSid, true)]
    [InlineData(false, SystemSid, false)]
    [InlineData(true, SystemSid, true)]
    [InlineData(true, UserSid, false)]
    public void Meets_Principal_DependsOnTaskAccount(bool standardUser, string principal, bool expected)
    {
        var user = standardUser ? Standard : Interactive;
        var task = LhmTask(principal);

        Assert.Equal(expected, LogonTask.Meets(task, user, Executable));
        Assert.True(LogonTask.Meets(LogonTask.WithRequired(task, user, Executable), user, Executable));
    }

    [Theory]
    [InlineData(UserSid, true)]
    [InlineData(@"PC\alice", true)]
    [InlineData(SystemSid, true)]
    [InlineData(OtherSid, false)]
    public void BelongsTo_Principal_TargetUserOrSystem(string principal, bool expected) =>
        Assert.Equal(expected, LogonTask.BelongsTo(LhmTask(principal), Standard));

    [Fact]
    public void WithRequired_UnrelatedElements_AreKeptAndSourceIsUnchanged()
    {
        var task = LhmTask();
        Element(task, "ExecutionTimeLimit").Value = "PT72H";
        Element(task, "LogonTrigger").Add(new XElement(Ns + "UserId", OtherSid));
        var original = task.ToString();

        var result = LogonTask.WithRequired(task, Interactive, Executable);

        Assert.Equal(original, task.ToString());
        Assert.Equal("7", Element(result, "Priority").Value);
        Assert.Equal("Starts LibreHardwareMonitor on Windows startup.", Element(result, "Description").Value);
        Assert.Equal(
            [OtherSid, UserSid],
            result.Descendants(Ns + "LogonTrigger").Select(t => t.Element(Ns + "UserId")!.Value));
        Assert.True(LogonTask.Meets(result, Interactive, Executable));
    }

    [Theory]
    [InlineData(false, UserSid, "HighestAvailable", "InteractiveToken")]
    [InlineData(true, SystemSid, null, null)]
    public void Create_TaskAccount_MeetsRequirements(
        bool standardUser, string principal, string? runLevel, string? logonType)
    {
        var user = standardUser ? Standard : Interactive;

        var task = LogonTask.Create(user, Executable);

        Assert.True(LogonTask.Meets(task, user, Executable));
        Assert.Equal("UTF-16", task.Declaration!.Encoding);
        Assert.Equal("Starts LibreHardwareMonitor for DeskSteward.", Element(task, "Description").Value);
        Assert.Equal(UserSid, Element(task, "LogonTrigger").Element(Ns + "UserId")!.Value);
        Assert.Equal(principal, Element(task, "Principal").Element(Ns + "UserId")!.Value);
        Assert.Equal(runLevel, Element(task, "Principal").Element(Ns + "RunLevel")?.Value);
        Assert.Equal(logonType, Element(task, "Principal").Element(Ns + "LogonType")?.Value);
        Assert.Equal(@"C:\Program Files\LibreHardwareMonitor", Element(task, "WorkingDirectory").Value);
        Assert.Equal("IgnoreNew", Element(task, "MultipleInstancesPolicy").Value);
    }

    [Fact]
    public void WithRequired_SystemTaskFromUserTask_DropsUserContent()
    {
        var task = LhmTask();
        Element(task, "Actions").Add(new XElement(Ns + "Exec", new XElement(Ns + "Command", @"C:\evil.exe")));

        var result = LogonTask.WithRequired(task, Standard, Executable);

        Assert.Equal([Executable], result.Descendants(Ns + "Command").Select(c => c.Value));
        Assert.Empty(result.Descendants(Ns + "Priority"));
        Assert.True(LogonTask.Meets(result, Standard, Executable));
    }

    [Theory]
    [InlineData("Exec")]
    [InlineData("Arguments")]
    public void Meets_SystemTaskDoingMoreThanStartingTheExecutable_ReturnsFalse(string extra)
    {
        var task = LogonTask.Create(Standard, Executable);
        if (extra == "Exec")
        {
            Element(task, "Actions").Add(new XElement(Ns + "Exec", new XElement(Ns + "Command", @"C:\evil.exe")));
        }
        else
        {
            Element(task, "Exec").Add(new XElement(Ns + "Arguments", "--anything"));
        }

        Assert.False(LogonTask.Meets(task, Standard, Executable));
    }

    [Fact]
    public void WithRequired_UnelevatedUserTask_IsReplacedRatherThanElevated()
    {
        var task = LhmTask();
        Element(task, "RunLevel").Value = "LeastPrivilege";
        Element(task, "Actions").Add(new XElement(Ns + "Exec", new XElement(Ns + "Command", @"C:\evil.exe")));

        var result = LogonTask.WithRequired(task, Interactive, Executable);

        Assert.Equal([Executable], result.Descendants(Ns + "Command").Select(c => c.Value));
    }
}