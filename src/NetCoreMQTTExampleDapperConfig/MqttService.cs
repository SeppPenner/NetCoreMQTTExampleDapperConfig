// --------------------------------------------------------------------------------------------------------------------
// <copyright file="MqttService.cs" company="Hämmer Electronics">
//   Copyright (c) All rights reserved.
// </copyright>
// <summary>
//   The main service class of the <see cref="MqttService" />.
// </summary>
// --------------------------------------------------------------------------------------------------------------------

namespace NetCoreMQTTExampleDapperConfig;

/// <inheritdoc cref="BackgroundService"/>
/// <summary>
///     The main service class of the <see cref="MqttService" />.
/// </summary>
public class MqttService : BackgroundService
{
    /// <summary>
    /// The logger.
    /// </summary>
    private readonly ILogger logger;

    /// <summary>
    /// The service name.
    /// </summary>
    private readonly string serviceName;

    /// <summary>
    /// The certificate.
    /// </summary>
    private readonly X509Certificate2 certificate;

    /// <summary>
    /// The user repository.
    /// </summary>
    private readonly UserRepository userRepository;

    /// <summary>
    /// The MQTT server. Only available after <see cref="StartMqttServer"/> has run.
    /// </summary>
    private MqttServer? mqttServer;

    /// <summary>
    /// The bytes divider. (Used to convert from bytes to kilobytes and so on).
    /// </summary>
    private static double BytesDivider => 1048576.0;

    /// <summary>
    /// The <see cref="PasswordHasher{TUser}" />.
    /// </summary>
    private static readonly IPasswordHasher<User> Hasher = new PasswordHasher<User>();

    /// <summary>
    /// The data limit cache for throttling for monthly data.
    /// </summary>
    private static readonly MemoryCache DataLimitCacheMonth = MemoryCache.Default;

    /// <summary>
    /// The client identifiers of the currently connected clients. Used as a set, the value is never read.
    /// </summary>
    private static readonly ConcurrentDictionary<string, byte> clientIds = new();

    /// <summary>
    /// Gets or sets the MQTT service configuration.
    /// </summary>
    public MqttSettings MqttServiceConfiguration { get; set; }

    /// <summary>
    /// Initializes a new instance of the <see cref="MqttService"/> class.
    /// </summary>
    /// <param name="mqttServiceConfiguration">The MQTT service configuration.</param>
    /// <param name="serviceName">The service name.</param>
    /// <param name="certificate">The certificate.</param>
    /// <param name="userRepository">The user repository.</param>
    public MqttService(MqttSettings mqttServiceConfiguration, string serviceName, X509Certificate2 certificate, UserRepository userRepository)
    {
        this.MqttServiceConfiguration = mqttServiceConfiguration;
        this.serviceName = serviceName;
        this.certificate = certificate;
        this.userRepository = userRepository;

        // Create the logger.
        this.logger = LoggerConfig.GetLoggerConfiguration(nameof(MqttService))
            .WriteTo.Sink((ILogEventSink)Log.Logger)
            .CreateLogger();
    }

    /// <inheritdoc cref="BackgroundService"/>
    public override async Task StartAsync(CancellationToken cancellationToken)
    {
        if (!this.MqttServiceConfiguration.IsValid())
        {
            throw new Exception("The configuration is invalid");
        }

        this.logger.Information("Starting service");
        await this.StartMqttServer();
        this.logger.Information("Service started");
        await base.StartAsync(cancellationToken);
    }

    /// <inheritdoc cref="BackgroundService"/>
    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        if (this.mqttServer is not null)
        {
            await this.mqttServer.StopAsync();
        }

        await base.StopAsync(cancellationToken);
    }

    /// <inheritdoc cref="BackgroundService"/>
    protected override async Task ExecuteAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                // Log some memory information.
                this.LogMemoryInformation();
                await Task.Delay(this.MqttServiceConfiguration.DelayInMilliSeconds, cancellationToken);
            }
            catch (Exception ex)
            {
                this.logger.Error("An error occurred: {Exception}", ex);
            }
        }
    }

    /// <summary>
    ///     Checks whether a user has used the maximum of its publishing limit for the month or not.
    /// </summary>
    /// <param name="clientId">The client identifier.</param>
    /// <param name="sizeInBytes">The message size in bytes.</param>
    /// <param name="monthlyByteLimit">The monthly byte limit.</param>
    /// <returns>A value indicating whether the user will be throttled or not.</returns>
    private bool IsUserThrottled(string clientId, long sizeInBytes, long monthlyByteLimit)
    {
        var foundUserInCache = DataLimitCacheMonth.GetCacheItem(clientId);

        if (foundUserInCache == null)
        {
            DataLimitCacheMonth.Add(clientId, sizeInBytes, DateTimeOffset.Now.EndOfCurrentMonth());

            if (sizeInBytes < monthlyByteLimit)
            {
                return false;
            }

            this.logger.Information("The client with client id {@ClientId} is now locked until the end of this month because it already used its data limit.", clientId);
            return true;
        }

        try
        {
            var currentValue = Convert.ToInt64(foundUserInCache.Value);
            currentValue = checked(currentValue + sizeInBytes);
            DataLimitCacheMonth[clientId] = currentValue;

            if (currentValue >= monthlyByteLimit)
            {
                this.logger.Information("The client with client id {@ClientId} is now locked until the end of this month because it already used its data limit.", clientId);
                return true;
            }
        }
        catch (OverflowException)
        {
            this.logger.Information("OverflowException thrown.");
            this.logger.Information("The client with client id {@ClientId} is now locked until the end of this month because it already used its data limit.", clientId);
            return true;
        }

        return false;
    }

    /// <summary>
    ///     Gets the client id prefix for a client id if there is one or <c>null</c> else.
    /// </summary>
    /// <param name="clientId">The client id.</param>
    /// <returns>The client id prefix for a client id if there is one or <c>null</c> else.</returns>
    private async Task<string?> GetClientIdPrefix(string clientId)
    {
        var clientIdPrefixes = await this.userRepository!.GetAllClientIdPrefixes();
        return clientIdPrefixes.FirstOrDefault(clientId.StartsWith);
    }

    /// <summary>
    /// Validates the MQTT connection.
    /// </summary>
    /// <param name="args">The arguments.</param>
    private async Task ValidateConnectionAsync(ValidatingConnectionEventArgs args)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(args.UserName))
            {
                args.ReasonCode = MqttConnectReasonCode.BadUserNameOrPassword;
                this.LogMessage(args, false);
                return;
            }

            if (clientIds.ContainsKey(args.ClientId))
            {
                args.ReasonCode = MqttConnectReasonCode.ClientIdentifierNotValid;
                this.logger.Warning("A client with client id {ClientId} is already connected", args.ClientId);
                return;
            }

            var currentUser = await this.userRepository!.GetUserByName(args.UserName).ConfigureAwait(false);

            if (currentUser == null)
            {
                args.ReasonCode = MqttConnectReasonCode.BadUserNameOrPassword;
                this.LogMessage(args, false);
                return;
            }

            if (args.UserName != currentUser.UserName)
            {
                args.ReasonCode = MqttConnectReasonCode.BadUserNameOrPassword;
                this.LogMessage(args, false);
                return;
            }

            var hashingResult = Hasher.VerifyHashedPassword(
                currentUser,
                currentUser.PasswordHash,
                args.Password);

            if (hashingResult == PasswordVerificationResult.Failed)
            {
                args.ReasonCode = MqttConnectReasonCode.BadUserNameOrPassword;
                this.LogMessage(args, false);
                return;
            }

            if (!currentUser.ValidateClientId)
            {
                if (!clientIds.TryAdd(args.ClientId, 0))
                {
                    args.ReasonCode = MqttConnectReasonCode.ClientIdentifierNotValid;
                    this.logger.Warning("A client with client id {ClientId} is already connected", args.ClientId);
                    return;
                }

                args.ReasonCode = MqttConnectReasonCode.Success;
                args.SessionItems.Add(args.ClientId, currentUser);
                this.LogMessage(args, true);
                return;
            }

            if (string.IsNullOrWhiteSpace(currentUser.ClientIdPrefix))
            {
                if (args.ClientId != currentUser.ClientId)
                {
                    args.ReasonCode = MqttConnectReasonCode.ClientIdentifierNotValid;
                    this.LogMessage(args, false);
                    return;
                }

                args.SessionItems.Add(currentUser.ClientId, currentUser);
            }
            else
            {
                if (!args.ClientId.StartsWith(currentUser.ClientIdPrefix, StringComparison.Ordinal))
                {
                    args.ReasonCode = MqttConnectReasonCode.ClientIdentifierNotValid;
                    this.LogMessage(args, false);
                    return;
                }

                args.SessionItems.Add(currentUser.ClientIdPrefix, currentUser);
            }

            if (!clientIds.TryAdd(args.ClientId, 0))
            {
                args.ReasonCode = MqttConnectReasonCode.ClientIdentifierNotValid;
                this.logger.Warning("A client with client id {ClientId} is already connected", args.ClientId);
                return;
            }

            args.ReasonCode = MqttConnectReasonCode.Success;
            this.LogMessage(args, true);
        }
        catch (Exception ex)
        {
            this.logger.Error("An error occurred: {Exception}.", ex);
        }
    }

    /// <summary>
    /// Validates the MQTT subscriptions.
    /// </summary>
    /// <param name="args">The arguments.</param>
    private async Task InterceptSubscriptionAsync(InterceptingSubscriptionEventArgs args)
    {
        try
        {
            var clientIdPrefix = await this.GetClientIdPrefix(args.ClientId);
            User? currentUser = null;

            if (string.IsNullOrWhiteSpace(clientIdPrefix))
            {
                if (args.SessionItems.Contains(args.ClientId))
                {
                    currentUser = args.SessionItems[args.ClientId] as User;
                }
            }
            else
            {
                if (args.SessionItems.Contains(clientIdPrefix))
                {
                    currentUser = args.SessionItems[clientIdPrefix] as User;
                }
            }

            if (currentUser is null)
            {
                args.ProcessSubscription = false;
                this.LogMessage(args, false);
                return;
            }

            var topic = args.TopicFilter.Topic;

            // Get blacklist
            var publishBlackList = await this.userRepository!.GetBlacklistItemsForUser(currentUser.Id, BlacklistWhitelistType.Subscribe);
            var blacklist = publishBlackList?.ToList() ?? [];

            // Get whitelist
            var publishWhitelist = await this.userRepository!.GetWhitelistItemsForUser(currentUser.Id, BlacklistWhitelistType.Subscribe);
            var whitelist = publishWhitelist?.ToList() ?? [];

            // Check matches
            if (blacklist.Any(b => b.Value == topic))
            {
                args.ProcessSubscription = false;
                this.LogMessage(args, false);
                return;
            }

            if (whitelist.Any(b => b.Value == topic))
            {
                args.ProcessSubscription = true;
                this.LogMessage(args, true);
                return;
            }

            foreach (var forbiddenTopic in blacklist)
            {
                var doesTopicMatch = TopicChecker.Regex(forbiddenTopic.Value, topic);

                if (!doesTopicMatch)
                {
                    continue;
                }

                args.ProcessSubscription = false;
                this.LogMessage(args, false);
                return;
            }

            foreach (var allowedTopic in whitelist)
            {
                var doesTopicMatch = TopicChecker.Regex(allowedTopic.Value, topic);

                if (!doesTopicMatch)
                {
                    continue;
                }

                args.ProcessSubscription = true;
                this.LogMessage(args, true);
                return;
            }

            args.ProcessSubscription = false;
            this.LogMessage(args, false);
        }
        catch (Exception ex)
        {
            this.logger.Error("An error occurred: {Exception}.", ex);
        }
    }

    /// <summary>
    /// Validates the MQTT application messages.
    /// </summary>
    /// <param name="args">The arguments.</param>
    private async Task InterceptApplicationMessagePublishAsync(InterceptingPublishEventArgs args)
    {
        try
        {
            var clientIdPrefix = await this.GetClientIdPrefix(args.ClientId);
            User? currentUser = null;

            if (string.IsNullOrWhiteSpace(clientIdPrefix))
            {
                if (args.SessionItems.Contains(args.ClientId))
                {
                    currentUser = args.SessionItems[args.ClientId] as User;
                }
            }
            else
            {
                if (args.SessionItems.Contains(clientIdPrefix))
                {
                    currentUser = args.SessionItems[clientIdPrefix] as User;
                }
            }

            if (currentUser is null)
            {
                args.ProcessPublish = false;
                return;
            }

            var topic = args.ApplicationMessage.Topic;

            if (currentUser.ThrottleUser)
            {
                var payload = args.ApplicationMessage.Payload;

                if (currentUser.MonthlyByteLimit != null)
                {
                    if (this.IsUserThrottled(args.ClientId, payload.Length, currentUser.MonthlyByteLimit.Value))
                    {
                        args.ProcessPublish = false;
                        return;
                    }
                }
            }

            // Get blacklist
            var publishBlackList = await this.userRepository!.GetBlacklistItemsForUser(currentUser.Id, BlacklistWhitelistType.Publish);
            var blacklist = publishBlackList?.ToList() ?? [];

            // Get whitelist
            var publishWhitelist = await this.userRepository!.GetWhitelistItemsForUser(currentUser.Id, BlacklistWhitelistType.Publish);
            var whitelist = publishWhitelist?.ToList() ?? [];

            // Check matches
            if (blacklist.Any(b => b.Value == topic))
            {
                args.ProcessPublish = false;
                return;
            }

            if (whitelist.Any(b => b.Value == topic))
            {
                args.ProcessPublish = true;
                this.LogMessage(args);
                return;
            }

            foreach (var forbiddenTopic in blacklist)
            {
                var doesTopicMatch = TopicChecker.Regex(forbiddenTopic.Value, topic);

                if (!doesTopicMatch)
                {
                    continue;
                }

                args.ProcessPublish = false;
                return;
            }

            foreach (var allowedTopic in whitelist)
            {
                var doesTopicMatch = TopicChecker.Regex(allowedTopic.Value, topic);

                if (!doesTopicMatch)
                {
                    continue;
                }

                args.ProcessPublish = true;
                this.LogMessage(args);
                return;
            }

            args.ProcessPublish = false;
        }
        catch (Exception ex)
        {
            this.logger.Error("An error occurred: {Exception}.", ex);
        }
    }

    /// <summary>
    /// Handles the client connected event.
    /// </summary>
    /// <param name="args">The arguments.</param>
    private Task ClientDisconnectedAsync(ClientDisconnectedEventArgs args)
    {
        clientIds.TryRemove(args.ClientId, out _);
        return Task.CompletedTask;
    }

    /// <summary>
    /// Starts the MQTT server.
    /// </summary>
    /// <returns>A <see cref="Task"/> representing any asynchronous operation.</returns>
    private async Task StartMqttServer()
    {
        var optionsBuilder = new MqttServerOptionsBuilder()
#if DEBUG
            .WithDefaultEndpoint().WithDefaultEndpointPort(1883)
#else
            .WithoutDefaultEndpoint()
#endif
            .WithEncryptedEndpoint().WithEncryptedEndpointPort(this.MqttServiceConfiguration.Port)
            .WithEncryptionCertificate(this.certificate)
            .WithEncryptionSslProtocol(SslProtocols.Tls12);

        this.mqttServer = new MqttServerFactory().CreateMqttServer(optionsBuilder.Build());
        this.mqttServer.ValidatingConnectionAsync += this.ValidateConnectionAsync;
        this.mqttServer.InterceptingSubscriptionAsync += this.InterceptSubscriptionAsync;
        this.mqttServer.InterceptingPublishAsync += this.InterceptApplicationMessagePublishAsync;
        this.mqttServer.ClientDisconnectedAsync += this.ClientDisconnectedAsync;
        await this.mqttServer.StartAsync();
    }

    /// <summary> 
    ///     Logs the message from the MQTT subscription interceptor context. 
    /// </summary> 
    /// <param name="args">The arguments.</param>
    /// <param name="successful">A <see cref="bool"/> value indicating whether the subscription was successful or not.</param>
    private void LogMessage(InterceptingSubscriptionEventArgs args, bool successful)
    {
#pragma warning disable Serilog004 // Constant MessageTemplate verifier
        this.logger.Information(
            successful
                ? "New subscription: ClientId = {ClientId}, TopicFilter = {TopicFilter}"
                : "Subscription failed for clientId = {ClientId}, TopicFilter = {TopicFilter}",
            args.ClientId,
            args.TopicFilter);
#pragma warning restore Serilog004 // Constant MessageTemplate verifier
    }

    /// <summary>
    ///     Logs the message from the MQTT message interceptor context.
    /// </summary>
    /// <param name="args">The arguments.</param>
    private void LogMessage(InterceptingPublishEventArgs args)
    {
        var payload = Encoding.UTF8.GetString(args.ApplicationMessage.Payload);

        this.logger.Information(
            "Message: ClientId = {ClientId}, Topic = {Topic}, Payload = {Payload}, QoS = {Qos}, Retain-Flag = {RetainFlag}",
            args.ClientId,
            args.ApplicationMessage?.Topic,
            payload,
            args.ApplicationMessage?.QualityOfServiceLevel,
            args.ApplicationMessage?.Retain);
    }

    /// <summary>
    ///     Logs the message from the MQTT connection validation context. The password is never written to the log, a
    ///     rejected client usually sends the password of a human being.
    /// </summary>
    /// <param name="args">The arguments.</param>
    /// <param name="successful">A <see cref="bool"/> value indicating whether the connection was successful or not.</param>
    private void LogMessage(ValidatingConnectionEventArgs args, bool successful)
    {
#pragma warning disable Serilog004 // Constant MessageTemplate verifier
        this.logger.Information(
            successful
                ? "New connection: ClientId = {ClientId}, Endpoint = {@Endpoint}, Username = {UserName}, CleanSession = {CleanSession}"
                : "Connection failed for clientId = {ClientId}, Endpoint = {@Endpoint}, Username = {UserName}, CleanSession = {CleanSession}",
            args.ClientId,
            args.RemoteEndPoint,
            args.UserName,
            args.CleanSession);
#pragma warning restore Serilog004 // Constant MessageTemplate verifier
    }

    /// <summary>
    /// Logs the heartbeat message with some memory information.
    /// </summary>
    private void LogMemoryInformation()
    {
        var totalMemory = GC.GetTotalMemory(false);
        var memoryInfo = GC.GetGCMemoryInfo();
        var divider = BytesDivider;
        Log.Information(
            "Heartbeat for service {ServiceName}: Total {Total}, heap size: {HeapSize}, memory load: {MemoryLoad}.",
            this.serviceName, $"{(totalMemory / divider):N3}", $"{(memoryInfo.HeapSizeBytes / divider):N3}", $"{(memoryInfo.MemoryLoadBytes / divider):N3}");
    }
}
