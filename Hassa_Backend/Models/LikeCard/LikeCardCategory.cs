using System.Text.Json;

namespace Hassa_Backend.Models.LikeCard;

public sealed class LikeCardCategory
{
    public int Id { get; set; }
    public int? ParentId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? ImageUrl { get; set; }
    public string? Description { get; set; }
    public List<LikeCardCategory> Children { get; set; } = [];

    public bool IsLeaf => Children.Count == 0;

    public static LikeCardCategory From(JsonElement element)
    {
        var category = new LikeCardCategory
        {
            Name = LikeCardJson.GetString(element, "categoryName") ?? string.Empty,
            ImageUrl = LikeCardJson.GetString(element, "amazonImage")
        };

        if (LikeCardJson.TryGetInt(element, out var id, "id"))
            category.Id = id;

        if (LikeCardJson.TryGetInt(element, out var parentId, "categoryParentId") && parentId != 0)
            category.ParentId = parentId;

        if (element.TryGetProperty("metaData", out var metaData) && metaData.ValueKind == JsonValueKind.Object)
            category.Description = LikeCardJson.GetString(metaData, "description");

        if (element.TryGetProperty("childs", out var childs) && childs.ValueKind == JsonValueKind.Array)
        {
            foreach (var child in childs.EnumerateArray())
                category.Children.Add(From(child));
        }

        return category;
    }
}
