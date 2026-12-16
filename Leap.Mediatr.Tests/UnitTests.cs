using Leap.Mediatr;

namespace Leap.Mediatr.Tests;

public sealed class UnitTests
{
    #region Helpers

    private sealed record Rename(string Name) : IRequest;

    private sealed class RenameHandler : IRequestHandler<Rename>
    {
        public Task Handle(Rename request, CancellationToken cancellationToken) => Task.CompletedTask;
    }

    private sealed class NullHandler : IRequestHandler<Rename>
    {
        public Task Handle(Rename request, CancellationToken cancellationToken) => null!;
    }

    #endregion

    #region Tests

    [Fact]
    public void Every_unit_value_is_equal()
    {
        // Arrange
        var unit = new Unit();

        // Act
        var text = unit.ToString();
        var hash = unit.GetHashCode();

        // Assert
        Assert.Equal(Unit.Value, unit);
        Assert.True(Unit.Value == unit);
        Assert.False(Unit.Value != unit);
        Assert.Equal(0, hash);
        Assert.Equal("()", text);
        Assert.True(unit.Equals((object)new Unit()));
    }

    [Fact]
    public async Task Completed_unit_task_is_shared()
    {
        // Arrange
        var task = Unit.Task;

        // Act
        var value = await task;

        // Assert
        Assert.Same(Unit.Task, task);
        Assert.Equal(Unit.Value, value);
    }

    [Fact]
    public async Task Void_handler_interface_returns_the_shared_unit_task()
    {
        // Arrange
        IRequestHandler<Rename, Unit> handler = new RenameHandler();

        // Act
        var response = handler.Handle(new Rename("ada"), CancellationToken.None);

        // Assert
        Assert.Same(Unit.Task, response);
        Assert.Equal(Unit.Value, await response);
    }

    [Fact]
    public async Task Void_handler_that_returns_null_fails()
    {
        // Arrange
        IRequestHandler<Rename, Unit> handler = new NullHandler();

        // Act
        var act = () => handler.Handle(new Rename("ada"), CancellationToken.None);

        // Assert
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(act);
        Assert.Contains(nameof(NullHandler), exception.Message);
    }

    #endregion
}
