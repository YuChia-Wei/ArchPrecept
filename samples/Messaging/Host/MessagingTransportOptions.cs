using Microsoft.Extensions.Configuration;

namespace MessagingSample.Host;

/// <summary>
/// 列出範例主機能讀取的訊息傳輸設定。選擇其中一項不會建立連線。
/// </summary>
public enum MessagingTransportProfile
{
    /// <summary>
    /// 選用記憶體內傳輸，不需要連線字串。
    /// </summary>
    InMemory,

    /// <summary>
    /// 選用 Apache Kafka，必須提供非空白的連線字串。
    /// </summary>
    Kafka,

    /// <summary>
    /// 選用 RabbitMQ，必須提供使用 AMQP 或 AMQPS 的絕對 URI。
    /// </summary>
    RabbitMq
}

/// <summary>
/// 示範應用程式主機如何選擇訊息傳輸方式，並驗證該方式需要的設定。
/// </summary>
/// <remarks>原始碼隨套件放在 samples/Messaging/Host，未編入參考契約的組件。範例不會連線到訊息代理程式。</remarks>
public sealed class MessagingTransportOptions
{
    /// <summary>
    /// 取得設定區段名稱。
    /// </summary>
    public const string SectionName = "Messaging";

    /// <summary>
    /// 取得選定的訊息傳輸設定檔。
    /// </summary>
    public MessagingTransportProfile Profile { get; private init; }

    /// <summary>
    /// 取得設定中填寫的 Kafka 連線字串。只在選用 Kafka 時檢查是否為空白。
    /// </summary>
    public string? KafkaConnectionString { get; private init; }

    /// <summary>
    /// 取得設定中填寫的 RabbitMQ 連線字串。只在選用 RabbitMQ 時檢查 URI 格式。
    /// </summary>
    public string? RabbitMqConnectionString { get; private init; }

    /// <summary>
    /// 讀取 Messaging 區段，依所選的傳輸方式檢查必要欄位。
    /// </summary>
    /// <param name="configuration">提供訊息傳輸設定的組態來源。</param>
    /// <returns>通過所選傳輸方式檢查的設定。</returns>
    /// <exception cref="InvalidOperationException">缺少設定區段、傳輸方式無效，或所選方式的必要設定未通過檢查。</exception>
    public static MessagingTransportOptions FromConfiguration(IConfiguration configuration)
    {
        var section = configuration.GetRequiredSection(SectionName);
        var profileValue = section[nameof(Profile)];
        if (!Enum.TryParse<MessagingTransportProfile>(profileValue, true, out var profile) || !Enum.IsDefined(profile))
        {
            throw new InvalidOperationException(
                $"{SectionName}:{nameof(Profile)} must be one of: InMemory, Kafka, RabbitMq.");
        }

        var options = new MessagingTransportOptions
        {
            Profile = profile,
            KafkaConnectionString = section["Kafka:ConnectionString"],
            RabbitMqConnectionString = section["RabbitMq:ConnectionString"]
        };

        options.Validate();
        return options;
    }

    /// <summary>
    /// 選用 Kafka 時取得已確認為非空白的連線字串。此檢查不會測試連線。
    /// </summary>
    /// <returns>Kafka 設定中的連線字串。其他傳輸方式不會驗證這個值。</returns>
    public string GetRequiredKafkaConnectionString()
    {
        return KafkaConnectionString!;
    }

    /// <summary>
    /// 選用 RabbitMQ 時取得已通過格式檢查的連線位址。
    /// </summary>
    /// <returns>RabbitMQ 的 AMQP 或 AMQPS 絕對 URI。請只在選用 RabbitMQ 時呼叫。</returns>
    public Uri GetRequiredRabbitMqUri()
    {
        return new Uri(RabbitMqConnectionString!, UriKind.Absolute);
    }

    /// <summary>
    /// 檢查所選傳輸方式是否具備必要設定。Kafka 檢查非空白字串，RabbitMQ 另檢查 URI 格式與通訊協定。
    /// </summary>
    private void Validate()
    {
        if (Profile == MessagingTransportProfile.Kafka && string.IsNullOrWhiteSpace(KafkaConnectionString))
        {
            throw new InvalidOperationException(
                $"{SectionName}:Kafka:ConnectionString is required for the Kafka profile.");
        }

        if (Profile != MessagingTransportProfile.RabbitMq)
        {
            return;
        }

        if (!Uri.TryCreate(RabbitMqConnectionString, UriKind.Absolute, out var uri) || (uri.Scheme != "amqp" && uri.Scheme != "amqps"))
        {
            throw new InvalidOperationException(
                $"{SectionName}:RabbitMq:ConnectionString must be an absolute amqp or amqps URI for the RabbitMq profile.");
        }
    }
}
