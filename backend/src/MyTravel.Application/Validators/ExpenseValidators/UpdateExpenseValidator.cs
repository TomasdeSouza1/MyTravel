using System;
using MyTravel.Application.DTOs.Expenses;
using FluentValidation;

namespace MyTravel.Application.Validators.ExpenseValidators;

public class UpdateExpenseValidator : AbstractValidator<UpdateExpenseDto>
{
    public UpdateExpenseValidator()
    {
        RuleFor(x => x.ActivityId)
            .Must(id => id !=Guid.Empty)
            .WithMessage("El Identificador de la actividad no puede estar vacio.")
            .When(x => x.ActivityId.HasValue); 

        RuleFor(x => x.OriginalAmount)
            .GreaterThanOrEqualTo(0).WithMessage("El monto del gasto debe ser mayor o igual a cero.")
            .LessThanOrEqualTo(100_000_000).WithMessage("El monto excede el límite máximo permitido.");

        RuleFor(x => x.OriginalCurrency)
            .NotEmpty().WithMessage("La moneda es obligatoria.")
            .Matches(@"^[A-Z]{3}$").WithMessage("La moneda debe ser un código ISO de 3 letras mayúsculas (ej. USD, EUR, ARS).");

        RuleFor(x => x.Category)
            .IsInEnum().WithMessage("La categoría del gasto no es válida.");

        RuleFor(x => x.Date)
            .NotEmpty().WithMessage("La fecha del gasto es obligatoria.");

        RuleFor(x => x.Notes)
            .MaximumLength(200).WithMessage("Las notas del gasto no pueden superar los 200 caracteres.")
            .When(x => !string.IsNullOrWhiteSpace(x.Notes));
    }
}