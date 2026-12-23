using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;

namespace BlueMoon.API.Infrastructure;

/// <summary>
/// Thông báo tiếng Việt cho các attribute kiểm tra dữ liệu ([Required], [StringLength]…) không tự khai báo ErrorMessage.
/// {0} là tên trường, {1} và {2} là các giới hạn của attribute.
/// </summary>
public sealed class VietnameseValidationMessages : IValidationMetadataProvider
{
    public void CreateValidationMetadata(ValidationMetadataProviderContext context)
    {
        foreach (var attribute in context.ValidationMetadata.ValidatorMetadata.OfType<ValidationAttribute>())
        {
            if (attribute.ErrorMessage is null && attribute.ErrorMessageResourceName is null)
                attribute.ErrorMessage = MessageFor(attribute);
        }
    }

    private static string MessageFor(ValidationAttribute attribute) => attribute switch
    {
        RequiredAttribute => "Trường {0} không được để trống.",
        StringLengthAttribute { MinimumLength: > 0 } => "Trường {0} phải dài từ {2} đến {1} ký tự.",
        StringLengthAttribute => "Trường {0} dài tối đa {1} ký tự.",
        RangeAttribute => "Trường {0} phải nằm trong khoảng từ {1} đến {2}.",
        MinLengthAttribute => "Trường {0} phải có ít nhất {1} phần tử.",
        MaxLengthAttribute => "Trường {0} có tối đa {1} phần tử.",
        EmailAddressAttribute => "Trường {0} không phải địa chỉ email hợp lệ.",
        _ => "Trường {0} không hợp lệ."
    };
}
