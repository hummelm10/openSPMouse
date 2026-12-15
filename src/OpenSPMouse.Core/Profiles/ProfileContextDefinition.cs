namespace OpenSPMouse.Core.Profiles;

/// <summary>Button overrides for a state reported by a supported application adapter.</summary>
public sealed class ProfileContextDefinition
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public List<ButtonBinding> Buttons { get; set; } = [];

    public ButtonBinding GetOrCreateButton(int key)
    {
        var existing = Buttons.FirstOrDefault(binding => binding.Key == key);
        if (existing is not null) return existing;
        var created = new ButtonBinding { Key = key };
        Buttons.Add(created);
        Buttons.Sort((a, b) => a.Key.CompareTo(b.Key));
        return created;
    }

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Id) || Id.Length > 64 ||
            Id.Any(ch => !(char.IsAsciiLetterOrDigit(ch) || ch is '.' or '_' or '-')))
            throw new InvalidDataException("A profile context needs a short application context ID.");
        if (string.IsNullOrWhiteSpace(Name) || Name.Length > 64)
            throw new InvalidDataException($"Context '{Id}' needs a short display name.");
        if (Buttons is null || Buttons.Any(b => b.Key < 1 || b.Key > 128) ||
            Buttons.Select(b => b.Key).Distinct().Count() != Buttons.Count)
            throw new InvalidDataException($"Context '{Id}' has invalid or duplicate button numbers.");
    }
}
