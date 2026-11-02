using BarberShop.Data;
using Microsoft.EntityFrameworkCore;

namespace BarberShop.Services
{
    public class AgendamentoService
    {
        private readonly AppDbContext _context;

        public AgendamentoService(AppDbContext context)
        {
            _context = context;
        }

        public async Task CriarAgendamentoAsync(
            int usuarioId,
            int barbeiroId,
            int servicoId,
            DateTime dataHora,
            decimal? valorTotal,
            string nomeCliente,
            string telefoneCliente,
            string? observacoes)
        {
            await _context.Database.ExecuteSqlInterpolatedAsync(
                $@"EXEC sp_CriarAgendamento
                    {usuarioId},
                    {barbeiroId},
                    {servicoId},
                    {dataHora},
                    {valorTotal ?? 0},
                    {nomeCliente},
                    {telefoneCliente},
                    {observacoes ?? (object)DBNull.Value}");
        }
    }
}
