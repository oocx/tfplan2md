using System.Globalization;

namespace Oocx.TfPlan2Md.HtmlGeneration;

/// <summary>
/// A small built-in table of common network ports, which the HTML report explains in a hover popover wherever a port
/// attribute shows one (171 specification §2.5).
/// </summary>
/// <remarks>
/// Static data compiled into the binary: nothing is looked up at run time (R6). The explanations name the service and
/// say what it carries; they do not judge the rule that opens the port.
/// Related feature: docs/features/171-html-output/specification.md (§2.5), architecture.md (§3.5.1).
/// </remarks>
internal static class WellKnownPorts
{
    /// <summary>The most ports a range lists by name; the rest are counted.</summary>
    internal const int MaxListedInRange = 5;

    /// <summary>The highest port number.</summary>
    private const int MaxPort = 65535;

    /// <summary>
    /// The well-known ports in ascending order. A list of objects, not a dictionary keyed by number: that one would add
    /// about 45 KB of generic code to the binary (docs/adr-015-size-sensitive-framework-features.md).
    /// </summary>
    private static readonly WellKnownPort[] Ports =
    [
        new(20, "FTP data transfer (unencrypted)"),
        new(21, "FTP control (unencrypted file transfer)"),
        new(22, "SSH: encrypted remote shell, also SFTP and SCP"),
        new(23, "Telnet: unencrypted remote shell"),
        new(25, "SMTP: mail transfer between servers"),
        new(53, "DNS: name resolution"),
        new(67, "DHCP server"),
        new(68, "DHCP client"),
        new(69, "TFTP: trivial file transfer (unencrypted)"),
        new(80, "HTTP: unencrypted web traffic"),
        new(88, "Kerberos authentication"),
        new(110, "POP3: mail retrieval (unencrypted)"),
        new(123, "NTP: time synchronisation"),
        new(135, "Microsoft RPC endpoint mapper"),
        new(137, "NetBIOS name service"),
        new(138, "NetBIOS datagram service"),
        new(139, "NetBIOS session service (older SMB)"),
        new(143, "IMAP: mail access (unencrypted)"),
        new(161, "SNMP: device monitoring"),
        new(162, "SNMP traps"),
        new(389, "LDAP: directory access (unencrypted)"),
        new(443, "HTTPS: web traffic over TLS"),
        new(445, "SMB: Windows file and printer sharing"),
        new(465, "SMTPS: mail submission over TLS"),
        new(500, "IKE: IPsec VPN key exchange"),
        new(514, "Syslog"),
        new(587, "SMTP mail submission"),
        new(636, "LDAPS: directory access over TLS"),
        new(853, "DNS over TLS"),
        new(993, "IMAPS: mail access over TLS"),
        new(995, "POP3S: mail retrieval over TLS"),
        new(1194, "OpenVPN"),
        new(1433, "Microsoft SQL Server"),
        new(1434, "SQL Server Browser service"),
        new(1521, "Oracle Database listener"),
        new(2049, "NFS: network file system"),
        new(2375, "Docker Engine API (unencrypted)"),
        new(2376, "Docker Engine API over TLS"),
        new(2379, "etcd client API"),
        new(2380, "etcd peer communication"),
        new(3268, "Active Directory Global Catalog (LDAP)"),
        new(3269, "Active Directory Global Catalog over TLS"),
        new(3306, "MySQL and MariaDB"),
        new(3389, "RDP: Windows Remote Desktop"),
        new(4500, "IPsec NAT traversal"),
        new(5432, "PostgreSQL"),
        new(5671, "AMQP over TLS (Azure Service Bus, Event Hubs)"),
        new(5672, "AMQP messaging (unencrypted)"),
        new(5985, "WinRM: Windows remote management over HTTP"),
        new(5986, "WinRM: Windows remote management over HTTPS"),
        new(6379, "Redis (unencrypted)"),
        new(6380, "Redis over TLS (Azure Cache for Redis)"),
        new(6443, "Kubernetes API server"),
        new(8080, "HTTP, common alternative port"),
        new(8443, "HTTPS, common alternative port"),
        new(9092, "Apache Kafka"),
        new(9200, "Elasticsearch REST API"),
        new(10250, "Kubernetes kubelet API"),
        new(11211, "Memcached"),
        new(27017, "MongoDB"),
        new(51820, "WireGuard VPN"),
    ];

    /// <summary>
    /// Decides whether an attribute holds ports, from the words of its last path segment: one of them is <c>port</c> or
    /// <c>ports</c> in any case, as in <c>destination_port_range</c>, <c>from_port</c>, <c>backendPort</c> or
    /// <c>WEBSITES_PORT</c>.
    /// </summary>
    /// <param name="path">The attribute path, such as <c>security_rule[0].destination_port_ranges</c>.</param>
    /// <returns><c>true</c> for a port attribute.</returns>
    internal static bool IsPortAttribute(string? path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return false;
        }

        var segment = path[(path.AsSpan().LastIndexOf('.') + 1)..];
        var bracket = segment.IndexOf('[', StringComparison.Ordinal);
        if (bracket >= 0)
        {
            segment = segment[..bracket];
        }

        var start = 0;
        for (var index = 0; index <= segment.Length; index++)
        {
            var end = index == segment.Length || !char.IsAsciiLetterOrDigit(segment[index]);
            if (!end && !(index > start && StartsCamelCaseWord(segment, index)))
            {
                continue;
            }

            if (IsPortWord(segment.AsSpan(start, index - start)))
            {
                return true;
            }

            start = end ? index + 1 : index;
        }

        return false;
    }

    /// <summary>
    /// Checks whether a letter starts a word inside a camelCase or PascalCase name: an uppercase letter after a
    /// lowercase letter or digit (<c>target|Port</c>), or the last uppercase letter of an acronym before a lowercase
    /// letter (<c>HTTPS|Port</c>). Uppercase names such as <c>HTTP_PORT</c> are split at their underscores only.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <param name="index">The index of the letter, after the first letter of the current word.</param>
    /// <returns><c>true</c> when a new word starts at <paramref name="index"/>.</returns>
    private static bool StartsCamelCaseWord(string name, int index)
    {
        if (!char.IsAsciiLetterUpper(name[index]))
        {
            return false;
        }

        var previous = name[index - 1];
        return !char.IsAsciiLetterUpper(previous)
            || (index + 1 < name.Length && char.IsAsciiLetterLower(name[index + 1]));
    }

    /// <summary>
    /// Explains the well-known ports in a port value: a port, a range such as <c>1433-1434</c>, or a comma-separated
    /// list of them.
    /// </summary>
    /// <param name="value">The value as the report shows it; one pair of surrounding quotes is ignored.</param>
    /// <returns>
    /// One entry per port or range that holds a well-known port, with its text; <c>null</c> when the value is not a
    /// port value or holds no well-known port.
    /// </returns>
    internal static IReadOnlyList<(string Ports, string Text)>? Explain(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var text = value.Trim();
        if (text.Length >= 2 && text[0] == '"' && text[^1] == '"')
        {
            text = text[1..^1];
        }

        var entries = new List<(string Ports, string Text)>();
        foreach (var token in text.Split(',', StringSplitOptions.TrimEntries))
        {
            if (!TryParseRange(token, out var low, out var high))
            {
                return null;
            }

            if (Describe(low, high) is { } description)
            {
                entries.Add((low == high ? Number(low) : Number(low) + "–" + Number(high), description));
            }
        }

        return entries.Count > 0 ? entries : null;
    }

    /// <summary>
    /// Checks whether a word names ports.
    /// </summary>
    /// <param name="word">A word of an attribute name.</param>
    /// <returns><c>true</c> for <c>port</c> and <c>ports</c>, in any case.</returns>
    private static bool IsPortWord(ReadOnlySpan<char> word)
        => word.Equals("port", StringComparison.OrdinalIgnoreCase) || word.Equals("ports", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Parses a port or a port range.
    /// </summary>
    /// <param name="token">The text, such as <c>22</c> or <c>1024-65535</c>.</param>
    /// <param name="low">The first port.</param>
    /// <param name="high">The last port.</param>
    /// <returns><c>true</c> for a valid port or range.</returns>
    private static bool TryParseRange(string token, out int low, out int high)
    {
        var dash = token.IndexOf('-', StringComparison.Ordinal);
        if (dash < 0)
        {
            var parsed = TryParsePort(token, out low);
            high = low;
            return parsed;
        }

        high = 0;
        return TryParsePort(token[..dash].Trim(), out low) && TryParsePort(token[(dash + 1)..].Trim(), out high) && low <= high;
    }

    /// <summary>
    /// Parses a port number written with digits only.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="port">The port.</param>
    /// <returns><c>true</c> for a number from 0 to 65535.</returns>
    private static bool TryParsePort(string text, out int port)
    {
        port = 0;
        return text.Length is > 0 and <= 5 && text.All(char.IsAsciiDigit)
            && int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out port) && port <= MaxPort;
    }

    /// <summary>
    /// Describes the well-known ports from <paramref name="low"/> to <paramref name="high"/>.
    /// </summary>
    /// <param name="low">The first port.</param>
    /// <param name="high">The last port.</param>
    /// <returns>The description, or <c>null</c> when the range holds no well-known port.</returns>
    private static string? Describe(int low, int high)
    {
        if (low == high)
        {
            return Array.Find(Ports, port => port.PortNumber == low)?.Text;
        }

        var known = Ports.Where(port => port.PortNumber >= low && port.PortNumber <= high).ToList();
        if (known.Count == 0)
        {
            return null;
        }

        var listed = string.Join("; ", known.Take(MaxListedInRange).Select(port => Number(port.PortNumber) + " " + port.Text));
        var rest = known.Count - MaxListedInRange;
        if (rest <= 0)
        {
            return "Includes " + listed;
        }

        return $"Includes {listed}; and {Number(rest)} more well-known {(rest == 1 ? "port" : "ports")}";
    }

    /// <summary>
    /// Formats a number without culture.
    /// </summary>
    /// <param name="value">The number.</param>
    /// <returns>The digits.</returns>
    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);

    /// <summary>
    /// A well-known port with its explanation.
    /// </summary>
    /// <param name="number">The port number.</param>
    /// <param name="text">The explanation.</param>
    private sealed class WellKnownPort(int number, string text)
    {
        /// <summary>Gets the port number.</summary>
        internal int PortNumber { get; } = number;

        /// <summary>Gets the explanation.</summary>
        internal string Text { get; } = text;
    }
}
