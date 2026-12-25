using UserApi.Core.Models.DTOs;

namespace UserApi.Helper;

public static class TreeHelper
{
    public static List<CategoryTreeDto> BuildTree(List<CategoryTreeDto> flat)
    {
        var dict = flat.ToDictionary(x => x.CategoryId);

        foreach (var c in flat)
        {
            if (c.ParentCategoryId is int pid &&
                dict.TryGetValue(pid, out var parent))
            {
                parent.Children.Add(c);
            }
        }

        var roots = flat
            .Where(x => x.ParentCategoryId == null)
            .ToList();

        void Order(CategoryTreeDto node)
        {
            node.Children = node.Children
                .OrderBy(x => x.Name)
                .ThenBy(x => x.Name_fa)
                .ToList();

            foreach (var child in node.Children)
            {
                Order(child);
            }
        }

        foreach (var root in roots)
        {
            Order(root);
        }

        return roots
            .OrderBy(x => x.Name)
            .ToList();
    }
}