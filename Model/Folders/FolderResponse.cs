using System.Text.Json.Serialization;

namespace SafetyCulture.Model.Folders
{
    /// <summary>
    /// One page of GET directory/v1/folders. Without ancestors the folders come back flat under
    /// <c>folders</c>; with ancestors they come back under <c>folders_with_ancestors</c> and <c>folders</c>
    /// is empty. <see cref="SafetyCulture.Client.SafetyCultureClient.GetFoldersAsync"/> returns every page
    /// merged into one response.
    /// </summary>
    public class FoldersResponse
    {
        [JsonPropertyName("folders")]
        public List<Folder> Folders { get; set; } = [];

        [JsonPropertyName("next_page_token")]
        public string? NextPageToken { get; set; }

        [JsonPropertyName("folders_with_ancestors")]
        public List<FolderWithAncestor> FoldersWithAncestors { get; set; } = [];

        [JsonPropertyName("folders_enabled")]
        public bool? FoldersEnabled { get; set; }

        [JsonPropertyName("folder_count")]
        public int? FolderCount { get; set; }
    }

    /// <summary>
    /// When returning a single folder
    /// </summary>
    public class FolderResponse
    {
        [JsonPropertyName("folder")]
        public Folder? Folder { get; set; }
    }
}
