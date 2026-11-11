using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;

namespace BarberShop.Tests;

public sealed class AppointmentTests : ApiTestBase
{
    [Fact]
    public async Task Owner_can_create_read_update_and_cancel_appointment()
    {
        using var authenticated = await LoginAsync();
        var created = await CreateAppointmentAsync(authenticated);
        var id = created.GetProperty("agendamentoId").GetInt32();
        Assert.Equal(TestData.ClientId, created.GetProperty("usuarioId").GetInt32());
        Assert.Equal("Confirmado", created.GetProperty("status").GetString());
        Assert.Equal(45m, created.GetProperty("valorTotal").GetDecimal());
        AssertNoSensitiveFields(created);

        using var read = await authenticated.GetAsync($"/api/agendamentos/{id}");
        Assert.Equal(HttpStatusCode.OK, read.StatusCode);
        Assert.Equal(id, (await JsonAsync(read)).GetProperty("agendamentoId").GetInt32());

        var edited = Appointment(FutureLocalDate.AddDays(1), service: 2, barber: 2);
        edited["observacoes"] = "Observação alterada";
        using var update = await authenticated.PutAsJsonAsync($"/api/agendamentos/{id}", edited);
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        var updated = await JsonAsync(update);
        Assert.Equal(2, updated.GetProperty("servicoId").GetInt32());
        Assert.Equal(System.Text.Json.JsonValueKind.Null, updated.GetProperty("valorTotal").ValueKind);
        Assert.Equal("Observação alterada", updated.GetProperty("observacoes").GetString());

        using var cancelled = await authenticated.PostAsync($"/api/agendamentos/{id}/cancelar", null);
        Assert.Equal(HttpStatusCode.NoContent, cancelled.StatusCode);
        var saved = await Factory.WithDatabaseAsync(db => db.Agendamentos.AsNoTracking().SingleAsync(a => a.AgendamentoId == id));
        Assert.Equal("Cancelado", saved.Status);
        Assert.Equal(TestData.ClientId, saved.UsuarioId);
    }

    [Fact]
    public async Task My_list_contains_only_the_authenticated_users_appointments()
    {
        using var owner = await LoginAsync();
        var first = await CreateAppointmentAsync(owner);
        using var other = await LoginAsync(TestData.OtherClientEmail);
        await CreateAppointmentAsync(other, Appointment(FutureLocalDate.AddHours(2)));

        using var response = await owner.GetAsync("/api/agendamentos/meus");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var list = (await JsonAsync(response)).EnumerateArray().ToArray();
        Assert.Single(list);
        Assert.Equal(first.GetProperty("agendamentoId").GetInt32(), list[0].GetProperty("agendamentoId").GetInt32());
        Assert.All(list, item => Assert.Equal(TestData.ClientId, item.GetProperty("usuarioId").GetInt32()));
        AssertNoSensitiveFields(await JsonAsync(response));
    }

    [Fact]
    public async Task Another_customer_cannot_read_modify_or_cancel_owners_appointment()
    {
        using var owner = await LoginAsync();
        var created = await CreateAppointmentAsync(owner);
        var id = created.GetProperty("agendamentoId").GetInt32();
        using var other = await LoginAsync(TestData.OtherClientEmail);

        using var read = await other.GetAsync($"/api/agendamentos/{id}");
        await AssertErrorAsync(read, HttpStatusCode.Forbidden);
        using var update = await other.PutAsJsonAsync($"/api/agendamentos/{id}", Appointment(FutureLocalDate.AddHours(2)));
        await AssertErrorAsync(update, HttpStatusCode.Forbidden);
        using var cancel = await other.PostAsync($"/api/agendamentos/{id}/cancelar", null);
        await AssertErrorAsync(cancel, HttpStatusCode.Forbidden);
        var saved = await Factory.WithDatabaseAsync(db => db.Agendamentos.AsNoTracking().SingleAsync(a => a.AgendamentoId == id));
        Assert.Equal("Confirmado", saved.Status);
        Assert.Equal(FutureLocalDate, saved.DataHora);
    }

    [Fact]
    public async Task Unknown_appointment_returns_404_for_read_update_and_cancel()
    {
        using var owner = await LoginAsync();
        using var read = await owner.GetAsync("/api/agendamentos/999999");
        await AssertErrorAsync(read, HttpStatusCode.NotFound);
        using var update = await owner.PutAsJsonAsync("/api/agendamentos/999999", Appointment());
        await AssertErrorAsync(update, HttpStatusCode.NotFound);
        using var cancel = await owner.PostAsync("/api/agendamentos/999999/cancelar", null);
        await AssertErrorAsync(cancel, HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Past_date_is_rejected()
    {
        using var owner = await LoginAsync();
        var past = Factory.Clock.GetUtcNow().ToOffset(TimeSpan.FromHours(-3)).DateTime.AddHours(-1);
        using var response = await owner.PostAsJsonAsync("/api/agendamentos", Appointment(past));
        await AssertErrorAsync(response, HttpStatusCode.BadRequest);
        Assert.Equal(0, await Factory.WithDatabaseAsync(db => db.Agendamentos.CountAsync()));
    }

    [Fact]
    public async Task Appointment_requires_local_date_without_utc_suffix()
    {
        using var owner = await LoginAsync();
        using var response = await owner.PostAsJsonAsync("/api/agendamentos", Appointment(DateTime.UtcNow.AddDays(7)));
        await AssertErrorAsync(response, HttpStatusCode.BadRequest);
    }

    [Theory]
    [InlineData(99999, 1, HttpStatusCode.NotFound)]
    [InlineData(1, 99999, HttpStatusCode.NotFound)]
    [InlineData(3, 1, HttpStatusCode.BadRequest)]
    [InlineData(4, 1, HttpStatusCode.BadRequest)]
    [InlineData(1, 3, HttpStatusCode.BadRequest)]
    public async Task Appointment_checks_references_and_active_service_category_and_barber(
        int service, int barber, HttpStatusCode expected)
    {
        using var owner = await LoginAsync();
        using var response = await owner.PostAsJsonAsync("/api/agendamentos", Appointment(service: service, barber: barber));
        await AssertErrorAsync(response, expected);
        Assert.Equal(0, await Factory.WithDatabaseAsync(db => db.Agendamentos.CountAsync()));
    }

    [Theory]
    [InlineData("status")]
    [InlineData("valorTotal")]
    [InlineData("usuarioId")]
    public async Task Caller_cannot_supply_status_price_or_owner(string field)
    {
        using var owner = await LoginAsync();
        var request = Appointment();
        request[field] = field switch
        {
            "valorTotal" => 0m,
            "usuarioId" => TestData.OtherClientId,
            _ => "Concluido"
        };
        using var response = await owner.PostAsJsonAsync("/api/agendamentos", request);
        await AssertErrorAsync(response, HttpStatusCode.BadRequest);
        Assert.Equal(0, await Factory.WithDatabaseAsync(db => db.Agendamentos.CountAsync()));
    }

    [Fact]
    public async Task Price_is_recalculated_from_the_selected_service_on_update()
    {
        using var owner = await LoginAsync();
        var created = await CreateAppointmentAsync(owner, Appointment(service: 2));
        Assert.Equal(System.Text.Json.JsonValueKind.Null, created.GetProperty("valorTotal").ValueKind);
        var id = created.GetProperty("agendamentoId").GetInt32();

        using var response = await owner.PutAsJsonAsync($"/api/agendamentos/{id}", Appointment(service: 1));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(45m, (await JsonAsync(response)).GetProperty("valorTotal").GetDecimal());
        var saved = await Factory.WithDatabaseAsync(db => db.Agendamentos.AsNoTracking().SingleAsync(a => a.AgendamentoId == id));
        Assert.Equal(45m, saved.ValorTotal);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(30)]
    public async Task Same_barber_cannot_be_reserved_at_same_or_overlapping_time(int startOffsetMinutes)
    {
        using var firstCustomer = await LoginAsync();
        await CreateAppointmentAsync(firstCustomer); // 14:00 a 14:45.
        using var secondCustomer = await LoginAsync(TestData.OtherClientEmail);
        using var response = await secondCustomer.PostAsJsonAsync("/api/agendamentos",
            Appointment(FutureLocalDate.AddMinutes(startOffsetMinutes), service: 2));
        await AssertErrorAsync(response, HttpStatusCode.Conflict);
        Assert.Equal(1, await Factory.WithDatabaseAsync(db => db.Agendamentos.CountAsync()));
    }

    [Fact]
    public async Task Adjacent_times_and_same_time_with_different_barber_are_allowed()
    {
        using var owner = await LoginAsync();
        await CreateAppointmentAsync(owner);
        await CreateAppointmentAsync(owner, Appointment(FutureLocalDate.AddMinutes(45), service: 2));
        await CreateAppointmentAsync(owner, Appointment(FutureLocalDate, barber: 2));
        Assert.Equal(3, await Factory.WithDatabaseAsync(db => db.Agendamentos.CountAsync()));
    }

    [Fact]
    public async Task Updating_to_occupied_interval_is_rejected_and_keeps_original_data()
    {
        using var owner = await LoginAsync();
        await CreateAppointmentAsync(owner);
        var created = await CreateAppointmentAsync(owner, Appointment(FutureLocalDate.AddHours(2)));
        var id = created.GetProperty("agendamentoId").GetInt32();

        using var response = await owner.PutAsJsonAsync($"/api/agendamentos/{id}", Appointment(FutureLocalDate.AddMinutes(15)));
        await AssertErrorAsync(response, HttpStatusCode.Conflict);
        var saved = await Factory.WithDatabaseAsync(db => db.Agendamentos.AsNoTracking().SingleAsync(a => a.AgendamentoId == id));
        Assert.Equal(FutureLocalDate.AddHours(2), saved.DataHora);
    }

    [Fact]
    public async Task Updating_without_changing_its_interval_does_not_conflict_with_itself()
    {
        using var owner = await LoginAsync();
        var created = await CreateAppointmentAsync(owner);
        var id = created.GetProperty("agendamentoId").GetInt32();
        var request = Appointment();
        request["observacoes"] = "Somente observações";
        using var response = await owner.PutAsJsonAsync($"/api/agendamentos/{id}", request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Cancellation_is_idempotent_preserves_history_and_releases_the_interval()
    {
        using var owner = await LoginAsync();
        var created = await CreateAppointmentAsync(owner);
        var id = created.GetProperty("agendamentoId").GetInt32();
        using var first = await owner.PostAsync($"/api/agendamentos/{id}/cancelar", null);
        using var second = await owner.PostAsync($"/api/agendamentos/{id}/cancelar", null);
        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, second.StatusCode);

        using var history = await owner.GetAsync("/api/agendamentos/meus");
        var historical = Assert.Single((await JsonAsync(history)).EnumerateArray().ToArray());
        Assert.Equal("Cancelado", historical.GetProperty("status").GetString());
        await CreateAppointmentAsync(owner);
        Assert.Equal(2, await Factory.WithDatabaseAsync(db => db.Agendamentos.CountAsync()));
    }

    [Fact]
    public async Task Cancelled_appointment_cannot_be_edited_back_to_confirmed()
    {
        using var owner = await LoginAsync();
        var created = await CreateAppointmentAsync(owner);
        var id = created.GetProperty("agendamentoId").GetInt32();
        using var cancel = await owner.PostAsync($"/api/agendamentos/{id}/cancelar", null);
        Assert.Equal(HttpStatusCode.NoContent, cancel.StatusCode);
        using var response = await owner.PutAsJsonAsync($"/api/agendamentos/{id}", Appointment(FutureLocalDate.AddDays(1)));
        await AssertErrorAsync(response, HttpStatusCode.Conflict);
    }
}
