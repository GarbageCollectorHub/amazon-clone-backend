using System.ComponentModel.DataAnnotations;
using System.Reflection;
using AMZN.Data;
using AMZN.Data.Entities;
using AMZN.DTOs.Account;
using AMZN.DTOs.Auth;
using AMZN.DTOs.Products;
using AMZN.DTOs.Products.Questions;
using AMZN.DTOs.Products.Reviews;
using AMZN.Models.Product;
using AMZN.Models.User;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace AMZN.Tests.Unit.Validation;

public class ValidationLimitTests
{
    // Сравниваем ограничение входного поля с длиной столбца в модели EF.
    // Оба должны совпадать с действующим контрактом; подключение к SQL не открываем.
    [Theory]
    [InlineData(typeof(ProductCreateFormModel), nameof(Product.Title), typeof(Product), 256)]
    [InlineData(typeof(ProductEditFormModel), nameof(Product.Title), typeof(Product), 256)]
    [InlineData(typeof(ReviewRequestDto), nameof(ProductReview.Title), typeof(ProductReview), 120)]
    [InlineData(typeof(ReviewRequestDto), nameof(ProductReview.Text), typeof(ProductReview), 4000)]
    [InlineData(typeof(ProductQuestionRequestDto), nameof(ProductQuestion.Text), typeof(ProductQuestion), 1024)]
    [InlineData(typeof(ProductQuestionAnswerRequestDto), nameof(ProductQuestionAnswer.Text), typeof(ProductQuestionAnswer), 2048)]
    public void InputLength_MatchesDatabaseColumn(Type inputType, string propertyName, Type entityType, int expectedLength)
    {
        var options = new DbContextOptionsBuilder<DataContext>()
            .UseSqlServer(@"Server=(localdb)\MSSQLLocalDB;Database=ValidationModelOnly;Integrated Security=True")
            .Options;
        using var db = new DataContext(options);
        var inputProperty = inputType.GetProperty(propertyName)!;
        var entityProperty = db.Model.FindEntityType(entityType)!.FindProperty(propertyName)!;

        int? inputMaxLength = inputProperty.GetCustomAttribute<StringLengthAttribute>()?.MaximumLength
            ?? inputProperty.GetCustomAttribute<MaxLengthAttribute>()?.Length;

        Assert.Equal(expectedLength, inputMaxLength);
        Assert.Equal(expectedLength, entityProperty.GetMaxLength());
    }

    // Аккаунт, созданный через MVC или API, должен подходить для входа и редактирования.
    // При входе не требуем новый минимум длины пароля у существующих пользователей.
    [Theory]
    [InlineData(typeof(LoginRequestDto), "Email", 0, 128)]
    [InlineData(typeof(RegisterRequestDto), "Email", 0, 128)]
    [InlineData(typeof(UserSignUpFormModel), "Email", 0, 128)]
    [InlineData(typeof(LoginRequestDto), "Password", 0, 72)]
    [InlineData(typeof(RegisterRequestDto), "Password", 8, 72)]
    [InlineData(typeof(UserSignUpFormModel), "Password", 8, 72)]
    [InlineData(typeof(RegisterRequestDto), "FirstName", 2, 64)]
    [InlineData(typeof(UserSignUpFormModel), "FirstName", 2, 64)]
    [InlineData(typeof(UpdateProfileRequestDto), "FirstName", 2, 64)]
    [InlineData(typeof(RegisterRequestDto), "LastName", 2, 64)]
    [InlineData(typeof(UserSignUpFormModel), "LastName", 2, 64)]
    [InlineData(typeof(UpdateProfileRequestDto), "LastName", 2, 64)]
    public void UserFields_UseSharedLimits(Type inputType, string field, int min, int max)
    {
        var length = inputType.GetProperty(field)!.GetCustomAttribute<StringLengthAttribute>()!;

        Assert.Equal(min, length.MinimumLength);
        Assert.Equal(max, length.MaximumLength);
    }

    // На регистрации и при смене пароля проверяем лимит BCrypt в байтах, а не в символах.
    [Theory]
    [InlineData(typeof(RegisterRequestDto), nameof(RegisterRequestDto.Password))]
    [InlineData(typeof(UserSignUpFormModel), nameof(UserSignUpFormModel.Password))]
    [InlineData(typeof(ChangePasswordRequestDto), nameof(ChangePasswordRequestDto.NewPassword))]
    public void NewPasswords_AllowUpTo72Utf8Bytes(Type inputType, string field)
    {
        var context = new ValidationContext(Activator.CreateInstance(inputType)!) { MemberName = field };
        // В UTF-8 буква «ї» занимает два байта. Вместе с четырьмя символами ASCII получаем ровно 72 байта.
        string password = "Aa12" + new string('ї', 34);

        Assert.True(Validator.TryValidateProperty(password, context, null));
        Assert.False(Validator.TryValidateProperty(password + "1", context, null));
    }

    // Формы и фильтры должны принимать цену ровно в миллион и отклонять превышение даже на цент.
    [Theory]
    [InlineData(typeof(ProductCreateFormModel), nameof(ProductCreateFormModel.Price))]
    [InlineData(typeof(ProductEditFormModel), nameof(ProductEditFormModel.Price))]
    [InlineData(typeof(ProductListQueryDto), nameof(ProductListQueryDto.MinPrice))]
    [InlineData(typeof(ProductListQueryDto), nameof(ProductListQueryDto.MaxPrice))]
    public void ProductPrices_EnforceTheSameDecimalMaximum(Type inputType, string field)
    {
        var context = new ValidationContext(Activator.CreateInstance(inputType)!) { MemberName = field };
        var errors = new List<ValidationResult>();

        Assert.True(Validator.TryValidateProperty(999_999.99m, context, errors));
        Assert.True(Validator.TryValidateProperty(1_000_000m, context, errors));
        Assert.False(Validator.TryValidateProperty(1_000_000.01m, context, errors));
        Assert.Single(errors);
    }

    // Проверяем обе границы рейтинга на запросах оценки и отзыва. За пределами диапазона
    // обе формы отклоняют значение и показывают фактические границы в тексте ошибки.
    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(5, true)]
    [InlineData(6, false)]
    public void RatingInputs_UseTheSameBoundsAndMessage(byte value, bool expectedValid)
    {
        foreach (object input in new object[] { new SetProductRatingRequestDto(), new ReviewRequestDto() })
        {
            var errors = new List<ValidationResult>();
            var context = new ValidationContext(input) { MemberName = nameof(ReviewRequestDto.Rating) };

            Assert.Equal(expectedValid, Validator.TryValidateProperty(value, context, errors));
            if (!expectedValid)
                Assert.Equal("Rating must be between 1 and 5", Assert.Single(errors).ErrorMessage);
        }
    }

    // Текст на один символ длиннее лимита вопроса отклоняется. Сообщение должно показать
    // предел вопроса (1024), а не более высокий предел, предназначенный для ответов.
    [Fact]
    public void QuestionLengthError_ShowsQuestionLimit()
    {
        var request = new ProductQuestionRequestDto { Text = new string('a', 1025) };
        var errors = new List<ValidationResult>();

        Assert.False(Validator.TryValidateObject(request, new ValidationContext(request), errors, true));
        Assert.Equal("Text must be between 5 and 1024 characters", Assert.Single(errors).ErrorMessage);
    }
}
