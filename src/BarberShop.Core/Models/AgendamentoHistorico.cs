using System;

namespace BarberShop.Models
{
    public class AgendamentoHistorico
    {
        public int Id { get; set; }
        public int AgendamentoId { get; set; }
        public string StatusAntigo { get; set; }
        public string StatusNovo { get; set; }
        public DateTime DataAlteracao { get; set; } = DateTime.Now;

        // Propriedade de navegação (opcional)
        public Agendamento Agendamento { get; set; }
    }
}