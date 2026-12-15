using System.Security.Cryptography;

namespace Cafe.Data;

// Один экземпляр на процесс. Код первого запуска не попадает в базу или HTML.
public sealed class StaffSetup
{
    private volatile string? _code;
    public bool Pending => _code != null;
    public bool Demo { get; }
    public StaffSetup(bool demo) => Demo = demo;

    public string Begin() => _code = Convert.ToHexString(RandomNumberGenerator.GetBytes(10));
    public bool Accepts(string? input) => _code is string code &&
        string.Equals(input?.Trim(), code, StringComparison.OrdinalIgnoreCase);
    public void Complete() => _code = null;
}
