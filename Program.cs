using Microsoft.EntityFrameworkCore;
using Fulgar_Final_Project.Data;
using Fulgar_Final_Project.Model;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");

builder.Services.AddDbContext<AppDbContext>(options => options.UseMySql(connectionString,
    ServerVersion.AutoDetect(connectionString))
);

var app = builder.Build();

// Create
app.MapPost("/todos", async (TodoInfo todo, AppDbContext db) =>
{
    db.Todo.Add(todo);
    await db.SaveChangesAsync();
    return Results.Created($"/todos/{todo.Id}", todo);
});

// Read all
app.MapGet("/todos", async (AppDbContext db) =>
{
    var todoList = await db.Todo.ToListAsync();
    return Results.Ok(todoList);
});

// Read by id
app.MapGet("/todos/{id}", async (int id, AppDbContext db) =>
{
    var todo = await db.Todo.FindAsync(id);
    return todo is not null ? Results.Ok(todo) : Results.NotFound();
});

// Update (full replace)
app.MapPut("/todos/{id}", async (int id, TodoInfo updated, AppDbContext db) =>
{
    var existing = await db.Todo.FindAsync(id);
    if (existing is null)
    {
        return Results.NotFound();
    }
    existing.Title = updated.Title;
    existing.Category = updated.Category;
    existing.DueDate = updated.DueDate;
    existing.StartDate = updated.StartDate;
    existing.CompletedAt = updated.CompletedAt;
    existing.Priority = updated.Priority;
    existing.Status = updated.Status;

    await db.SaveChangesAsync();
    return Results.Ok(existing);
});

// Patch (partial update)
app.MapPatch("/todo/{id}", async (int id, TodoPatch patch, AppDbContext db) =>
{
    var existing = await db.Todo.FindAsync(id);
    if (existing is null)
    {
        return Results.NotFound();
    }

    // Partial updates for strings
    if (patch.Title is not null) existing.Title = patch.Title;
    if (patch.Category is not null) existing.Category = patch.Category;
    if (patch.Priority is not null) existing.Priority = patch.Priority;
    if (patch.Status is not null) existing.Status = patch.Status;

    //update for non bullable database fields (Dates)
    if (patch.StartDate.HasValue) existing.StartDate = patch.StartDate.Value;
    if (patch.DueDate.HasValue) existing.DueDate = patch.DueDate.Value;

    existing.CompletedAt = patch.CompletedAt;

    // Smart Business Rule: If a user clears out the completed date, 
    // automatically push their status back to Pending.
    if (existing.CompletedAt is null && existing.Status?.ToLower() == "completed")
    {
        existing.Status = "Pending";
    }

    await db.SaveChangesAsync();
    return Results.Ok(existing);
});

// Delete
app.MapDelete("/todo/{id}", async (int id, AppDbContext db) =>
{
    var todo = await db.Todo.FindAsync(id);
    if (todo is null)
    {
        return Results.NotFound();
    }

    db.Todo.Remove(todo);
    await db.SaveChangesAsync();
    return Results.NoContent();
});

//advance feature


app.MapGet("/tasks", async (DateOnly? from, DateOnly? to, AppDbContext db) =>
{
    var query = db.Todo.AsNoTracking();

    if (from.HasValue)
    {
        query = query.Where(t => t.StartDate >= from.Value);
    }

    if (to.HasValue)
    {
        query = query.Where(t => t.StartDate <= to.Value);
    }

    var filteredTasks = await query.ToListAsync();
    return Results.Ok(filteredTasks);
});


app.MapGet("/tasks/summary", async (AppDbContext db) =>
{
    // Convert the current time to a DateOnly
    var today = DateOnly.FromDateTime(DateTime.UtcNow);

    var total = await db.Todo.CountAsync();

    var pending = await db.Todo.CountAsync(t => t.Status != null && t.Status.ToLower() == "pending");
    var completed = await db.Todo.CountAsync(t => t.Status != null && t.Status.ToLower() == "completed");

    // FIX: Removed .HasValue and .Value because your DueDate can never be null!
    var overdue = await db.Todo.CountAsync(t => t.Status != null
                                            && t.Status.ToLower() == "pending"
                                            && t.DueDate < today);

    double percentage = total > 0 ? ((double)completed / total) * 100 : 0;

    return Results.Ok(new
    {
        TotalPending = pending,
        TotalCompleted = completed,
        TotalOverdue = overdue,
        CompletionPercentage = Math.Round(percentage, 2)
    });
});

app.Run();