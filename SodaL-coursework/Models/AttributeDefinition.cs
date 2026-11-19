namespace SodaL_coursework.Models;

public sealed class AttributeDefinition
{
    public int Id { get; set; }
    public int CategoryId { get; set; }
    public Category Category { get; set; } = null!;
    public string Name { get; set; } = string.Empty;
    public AttributeDataType DataType { get; set; }
    public string? Unit { get; set; }
    public bool IsFilterable { get; set; }
    public bool IsComparable { get; set; }
    public int SortOrder { get; set; }
    public List<ProductAttributeValue> Values { get; set; } = [];
}
