using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using MyTravel.Api.Extensions;
using MyTravel.Application.DTOs.Expenses;
using MyTravel.Application.Interfaces.Expense;

namespace MyTravel.Api.Controllers;

[ApiController]
public class ExpensesController(IExpenseService expenseService) : ControllerBase
{
    [HttpGet("api/trips/{tripId:guid}/expenses")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(TripBudgetSummaryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetExpensesByTripId(Guid tripId)
    {
        Guid? userId = null;
        if (User.Identity?.IsAuthenticated == true)
        {
            userId = User.GetUserId();
        }

        var summary = await expenseService.GetExpensesByTripIdAsync(tripId, userId);

        if (summary == null)
        {
            return Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "No encontrado",
                detail: "El viaje no existe o no tienes permiso para ver sus gastos.");
        }

        return Ok(summary);
    }

    [HttpGet("api/expenses/{id:guid}")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ExpenseResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetExpenseById(Guid id)
    {
        Guid? userId = null;
        if (User.Identity?.IsAuthenticated == true)
        {
            userId = User.GetUserId();
        }

        var expense = await expenseService.GetExpenseByIdAsync(id, userId);

        if (expense == null)
        {
            return Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "No encontrado",
                detail: "El gasto no existe o no tienes permiso para verlo.");
        }

        return Ok(expense);
    }

    [HttpPost("api/trips/{tripId:guid}/expenses")]
    [Authorize]
    [ProducesResponseType(typeof(ExpenseResponseDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> AddExpense(Guid tripId, [FromBody] CreateExpenseDto dto)
    {
        var userId = User.GetUserId();
        var expense = await expenseService.AddExpenseAsync(tripId, userId, dto);

        if (expense == null)
        {
            return Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "No encontrado",
                detail: "El viaje no existe o no tienes permiso para agregar gastos.");
        }

        return CreatedAtAction(nameof(GetExpenseById), new { id = expense.Id }, expense);
    }

    [HttpPut("api/expenses/{id:guid}")]
    [Authorize]
    [ProducesResponseType(typeof(ExpenseResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateExpense(Guid id, [FromBody] UpdateExpenseDto dto)
    {
        var userId = User.GetUserId();
        var updatedExpense = await expenseService.UpdateExpenseAsync(id, userId, dto);

        if (updatedExpense == null)
        {
            return Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "No encontrado",
                detail: "El gasto no existe o no tienes permiso para actualizarlo.");
        }

        return Ok(updatedExpense);
    }

    [HttpDelete("api/expenses/{id:guid}")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteExpense(Guid id)
    {
        var userId = User.GetUserId();
        var deleted = await expenseService.DeleteExpenseAsync(id, userId);

        if (!deleted)
        {
            return Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "No encontrado",
                detail: "El gasto no existe o no tienes permiso para eliminarlo.");
        }

        return NoContent();
    }
}
