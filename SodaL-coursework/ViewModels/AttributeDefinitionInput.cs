using System.ComponentModel.DataAnnotations;
using SodaL_coursework.Models;

namespace SodaL_coursework.ViewModels;

public sealed class AttributeDefinitionInput
{
    [Required, StringLength(100)]
    public string Name { get; set; } = string.Empty;
    [EnumDataType(typeof(AttributeDataType))]
    public AttributeDataType DataType { get; set; }
    [StringLength(30)]
    public string? Unit { get; set; }
    public bool IsFilterable { get; set; }
    public bool IsComparable { get; set; }
    [Range(0, int.MaxValue)]
    public int SortOrder { get; set; }
}

public sealed record DefinitionListItem(int Id, string Name, AttributeDataType DataType,
    string? Unit, bool IsFilterable, bool IsComparable, int SortOrder, int ValueCount);
