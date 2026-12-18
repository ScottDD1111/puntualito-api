namespace CleanArchitecture.Application.Groups.Dtos;

public class GroupPersonProfilesResult
{
    public bool Succeeded { get; set; }
    public string? ErrorMessage { get; set; }
    public List<PersonProfileDto> Profiles { get; set; } = new();
    public int TotalCount { get; set; }

    public static GroupPersonProfilesResult Success(List<PersonProfileDto> profiles)
    {
        return new GroupPersonProfilesResult
        {
            Succeeded = true,
            Profiles = profiles,
            TotalCount = profiles.Count
        };
    }

    public static GroupPersonProfilesResult Failure(string errorMessage)
    {
        return new GroupPersonProfilesResult
        {
            Succeeded = false,
            ErrorMessage = errorMessage,
            Profiles = new List<PersonProfileDto>(),
            TotalCount = 0
        };
    }
}
