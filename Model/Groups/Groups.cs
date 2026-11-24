using System.Text.Json.Serialization;

namespace SafetyCulture.Model.Groups
{
    /// <summary>A group in the organisation, as GET /groups lists it.</summary>
    public class MittiGroup
    {
        [JsonPropertyName("id")]
        public string? Id { get; set; }

        [JsonPropertyName("name")]
        public string? Name { get; set; }
    }

    public class ListGroupsResponse
    {
        [JsonPropertyName("groups")]
        public List<MittiGroup> Groups { get; set; } = [];
    }

    /// <summary>
    /// A group a user is in, as GET /accounts/organisation/v1/accounts/user/{user_id}/groups lists it.
    /// <see cref="Dynamic"/> is true for a group whose members are set by membership rules.
    /// </summary>
    public class MittiUserGroup
    {
        [JsonPropertyName("id")]
        public string? Id { get; set; }

        [JsonPropertyName("name")]
        public string? Name { get; set; }

        /// <summary>"org" for the organisation itself, "group" for a group.</summary>
        [JsonPropertyName("type")]
        public string? Type { get; set; }

        [JsonPropertyName("dynamic")]
        public bool Dynamic { get; set; }
    }

    public class UserGroupsResponse
    {
        [JsonPropertyName("groups")]
        public List<MittiUserGroup> Groups { get; set; } = [];
    }

    public class AddUserToGroupRequest
    {
        [JsonPropertyName("user_id")]
        public required string UserId { get; set; }
    }

    /// <summary>Body of POST /directory/v1/users/folders/membership: folder id to the users to add to it.</summary>
    public class AddUsersToFoldersRequest
    {
        [JsonPropertyName("assignments")]
        public Dictionary<string, FolderUserIds> Assignments { get; set; } = [];
    }

    public class FolderUserIds
    {
        [JsonPropertyName("user_ids")]
        public List<string> UserIds { get; set; } = [];
    }

    public class AddUsersToFoldersResponse
    {
        [JsonPropertyName("assignments")]
        public Dictionary<string, FolderAssignmentResult> Assignments { get; set; } = [];
    }

    public class FolderAssignmentResult
    {
        /// <summary>User id to STATUS_ADDED, STATUS_ALREADY_DIRECT_MEMBER, STATUS_ALREADY_INHERITED_MEMBER, ...</summary>
        [JsonPropertyName("users")]
        public Dictionary<string, string> Users { get; set; } = [];
    }

    public class RemoveFolderUsersResponse
    {
        /// <summary>User id to UNKNOWN, REMOVED or NOT_FOUND.</summary>
        [JsonPropertyName("user_status")]
        public Dictionary<string, string> UserStatus { get; set; } = [];
    }

    public class FolderUsersResponse
    {
        [JsonPropertyName("user_ids")]
        public List<string> UserIds { get; set; } = [];
    }

    /// <summary>The site membership statuses that mean the user can now see the folder.</summary>
    public static class FolderMembershipStatus
    {
        public const string Added = "STATUS_ADDED";
        public const string AlreadyDirectMember = "STATUS_ALREADY_DIRECT_MEMBER";
        public const string AlreadyInheritedMember = "STATUS_ALREADY_INHERITED_MEMBER";

        public static bool IsMember(string? status) =>
            status is Added or AlreadyDirectMember or AlreadyInheritedMember;
    }
}
