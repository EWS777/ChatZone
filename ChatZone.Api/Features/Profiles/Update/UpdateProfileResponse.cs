using System.Text.Json.Serialization;

namespace ChatZone.Features.Profiles.Update;

public class UpdateProfileResponse
{
    public required string Username { get; set; }
    public required string Email { get; set; }

    // only for the controller
    [JsonIgnore]
    public string? AccessToken { get; set; }
    [JsonIgnore]
    public string? RefreshToken { get; set; }
}