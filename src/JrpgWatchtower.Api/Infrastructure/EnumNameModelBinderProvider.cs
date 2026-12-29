using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace JrpgWatchtower.Api.Infrastructure;

// The default binder also accepts numbers.
public sealed class EnumNameModelBinderProvider : IModelBinderProvider
{
    public IModelBinder? GetBinder(ModelBinderProviderContext context) =>
        context.Metadata.IsEnum ? new EnumNameModelBinder() : null;

    private sealed class EnumNameModelBinder : IModelBinder
    {
        public Task BindModelAsync(ModelBindingContext bindingContext)
        {
            var result = bindingContext.ValueProvider.GetValue(bindingContext.ModelName);
            if (result == ValueProviderResult.None)
            {
                return Task.CompletedTask;
            }

            bindingContext.ModelState.SetModelValue(bindingContext.ModelName, result);
            var value = result.FirstValue;
            if (string.IsNullOrWhiteSpace(value) && bindingContext.ModelMetadata.IsReferenceOrNullableType)
            {
                bindingContext.Result = ModelBindingResult.Success(null);
                return Task.CompletedTask;
            }

            var enumType = bindingContext.ModelMetadata.UnderlyingOrModelType;
            var name = Enum.GetNames(enumType)
                .FirstOrDefault(candidate => candidate.Equals(value, StringComparison.OrdinalIgnoreCase));
            if (name is null)
            {
                bindingContext.ModelState.TryAddModelError(
                    bindingContext.ModelName,
                    $"The value must be one of: {string.Join(", ", Enum.GetNames(enumType))}.");
                return Task.CompletedTask;
            }

            bindingContext.Result = ModelBindingResult.Success(Enum.Parse(enumType, name));
            return Task.CompletedTask;
        }
    }
}
