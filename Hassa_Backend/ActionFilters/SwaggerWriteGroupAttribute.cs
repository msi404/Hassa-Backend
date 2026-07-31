namespace Hassa_Backend.ActionFilters
{
    /// <summary>
    /// Narrows which OpenAPI documents a controller's write actions (POST/PUT/PATCH/DELETE)
    /// appear in, while the class-level <see cref="SwaggerGroupAttribute"/> keeps governing reads.
    /// <para>
    /// Exists because CRUD actions are declared on <c>CrudControllerBase</c>, so a subclass cannot
    /// annotate them without overriding every one. This lets a controller publish its reads to the
    /// app document and keep writes dashboard-only in a single line.
    /// </para>
    /// A method-level <see cref="SwaggerGroupAttribute"/> is more specific and still wins.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = false)]
    public sealed class SwaggerWriteGroupAttribute : Attribute
    {
        public IReadOnlyList<string> GroupNames { get; }

        public SwaggerWriteGroupAttribute(params string[] groupNames)
        {
            GroupNames = groupNames.Select(g => g.ToLower()).ToList();
        }
    }
}
