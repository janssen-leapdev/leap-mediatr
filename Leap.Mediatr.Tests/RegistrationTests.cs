using Leap.Mediatr;
using Leap.Mediatr.Tests.Duplicates;
using Leap.Mediatr.Tests.InvalidHandlers;
using Leap.Mediatr.Tests.Ordering;
using Leap.Mediatr.Tests.Scanning;
using Microsoft.Extensions.DependencyInjection;

namespace Leap.Mediatr.Tests;

public sealed class RegistrationTests
{
    #region Helpers

    private static ServiceCollection Services() => new();

    private static ServiceProvider Scan(Type marker, Func<Type, bool> include) =>
        Host.Build(configureMediator: configuration =>
            configuration.RegisterServicesFromAssembly(marker.Assembly, include));

    #endregion

    #region Tests

    [Fact]
    public async Task Assembly_scan_registers_public_and_internal_handlers()
    {
        // Arrange
        await using var provider = Scan(typeof(ScannedPing), type => type.Namespace == typeof(ScannedPing).Namespace);
        var mediator = provider.GetRequiredService<IMediator>();

        // Act
        var hello = await mediator.Send(new ScannedPing("hello"));
        var rename = await mediator.Send(new ScannedRename("ada"));
        var hidden = await mediator.Send(new InternalPing("hidden"));

        // Assert
        Assert.Equal("HELLO", hello);
        Assert.Equal(Unit.Value, rename);
        Assert.Equal("hidden", hidden);
    }

    [Fact]
    public async Task Assembly_filter_leaves_other_namespaces_unregistered()
    {
        // Arrange
        await using var provider = Scan(typeof(ScannedPing), type => type.Namespace == typeof(ScannedPing).Namespace);
        var mediator = provider.GetRequiredService<IMediator>();

        // Act
        var send = () => mediator.Send(new OrderRequest("nope"));

        // Assert
        var exception = await Assert.ThrowsAsync<HandlerNotFoundException>(send);
        Assert.Equal(typeof(OrderRequest), exception.RequestType);
    }

    [Fact]
    public void Duplicate_handlers_are_rejected_while_scanning()
    {
        // Arrange
        var services = Services();

        // Act
        var register = () => services.AddLeapMediator(configuration =>
            configuration.RegisterServicesFromAssembly(
                typeof(DuplicatePing).Assembly,
                type => type.Namespace == typeof(DuplicatePing).Namespace));

        // Assert
        var exception = Assert.Throws<DuplicateHandlerRegistrationException>(register);
        var implementations = exception.Duplicates.Single().Implementations;
        Assert.Contains(typeof(FirstDuplicateHandler), implementations);
        Assert.Contains(typeof(SecondDuplicateHandler), implementations);
    }

    [Fact]
    public void Handler_without_a_public_constructor_is_rejected_while_scanning()
    {
        // Arrange
        var services = Services();

        // Act
        var register = () => services.AddLeapMediator(configuration =>
            configuration.RegisterServicesFromAssembly(
                typeof(PrivateCtorHandler).Assembly,
                type => type == typeof(PrivateCtorHandler)));

        // Assert
        var exception = Assert.Throws<InvalidOperationException>(register);
        Assert.Contains(nameof(PrivateCtorHandler), exception.Message);
    }

    [Fact]
    public async Task Abstract_handlers_are_not_registered()
    {
        // Arrange
        await using var provider = Scan(
            typeof(AbstractHandler),
            type => type == typeof(AbstractHandler) || type == typeof(AbstractRequest));
        var mediator = provider.GetRequiredService<IMediator>();

        // Act
        var send = () => mediator.Send(new AbstractRequest());

        // Assert
        var exception = await Assert.ThrowsAsync<HandlerNotFoundException>(send);
        Assert.Equal(typeof(AbstractRequest), exception.RequestType);
    }

    [Fact]
    public void AddLeapMediator_can_be_called_only_once()
    {
        // Arrange
        var services = Services();
        services.AddLeapMediator();

        // Act
        var register = () => services.AddLeapMediator();

        // Assert
        var exception = Assert.Throws<InvalidOperationException>(register);
        Assert.Contains("already registered", exception.Message);
    }

    [Fact]
    public void Configuration_cannot_change_after_registration()
    {
        // Arrange
        LeapMediatorConfiguration? configuration = null;
        var services = Services();
        services.AddLeapMediator(captured => configuration = captured);

        // Act
        var change = () => configuration!.AddOpenBehavior(typeof(OuterBehavior<,>));

        // Assert
        var exception = Assert.Throws<InvalidOperationException>(change);
        Assert.Contains("cannot be changed", exception.Message);
    }

    [Fact]
    public void Open_behavior_must_implement_the_pipeline_interface()
    {
        // Arrange
        var services = Services();

        // Act
        var register = () => services.AddLeapMediator(configuration =>
            configuration.AddOpenBehavior(typeof(List<>)));

        // Assert
        var exception = Assert.Throws<ArgumentException>(register);
        Assert.Contains(nameof(IPipelineBehavior<int, int>), exception.Message);
    }

    [Fact]
    public void Open_behavior_cannot_be_added_twice()
    {
        // Arrange
        var services = Services();

        // Act
        var register = () => services.AddLeapMediator(configuration =>
        {
            configuration.AddOpenBehavior(typeof(OuterBehavior<,>));
            configuration.AddOpenBehavior(typeof(OuterBehavior<,>));
        });

        // Assert
        var exception = Assert.Throws<ArgumentException>(register);
        Assert.Contains("already registered", exception.Message);
    }

    [Fact]
    public void Marker_type_scans_the_whole_assembly_that_contains_it()
    {
        // Arrange
        var services = Services();

        // Act
        var register = () => services.AddLeapMediator(typeof(ScannedPing));

        // Assert
        var exception = Assert.Throws<InvalidOperationException>(register);
        Assert.Contains(nameof(PrivateCtorHandler), exception.Message);
    }

    [Fact]
    public void Marker_types_from_one_assembly_are_scanned_once()
    {
        // Arrange
        var services = Services();

        // Act
        services.AddLeapMediator(typeof(Unit), typeof(Mediator));
        using var provider = services.BuildServiceProvider();

        // Assert
        Assert.IsAssignableFrom<IMediator>(provider.GetRequiredService<ISender>());
        Assert.IsAssignableFrom<IMediator>(provider.GetRequiredService<IPublisher>());
    }

    [Fact]
    public void Marker_type_is_required()
    {
        // Arrange
        var services = Services();

        // Act
        var register = () => services.AddLeapMediator((Type)null!);

        // Assert
        Assert.Throws<ArgumentNullException>(register);
    }

    [Fact]
    public void Notification_publisher_must_be_a_concrete_publisher()
    {
        // Arrange
        var services = Services();

        // Act
        var register = () => services.AddLeapMediator(configuration =>
            configuration.NotificationPublisherType = typeof(string));

        // Assert
        var exception = Assert.Throws<InvalidOperationException>(register);
        Assert.Contains(nameof(INotificationPublisher), exception.Message);
    }

    #endregion
}
