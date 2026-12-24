using System;
namespace RccManager.Domain.Entities
{
    public class Pagamento : BaseEntity
    {
        public Guid InscricaoId { get; set; }

        public string TipoPagamento { get; set; }
        public string Status { get; set; }
        public string LinkPagamento { get; set; }
        public string LinkCancelamento { get; set; }
        public string LinkQrCodePNG { get; set; }
        public string LinkQrCodeBase64 { get; set; }
        public string QRCodeCopiaCola { get; set; }
        public decimal Valor { get; set; }
        public decimal ValorLiquido { get; set; }
        public decimal TaxaServico { get; set; }
        public decimal TaxaFinanceira { get; set; }
        public DateTime DataCriacao { get; set; }
        public DateTime? DataExpiracao { get; set; }
        public DateTime? DataPagamento { get; set; }
        public DateTime? DataCancelamento { get; set; }

        public virtual Inscricao Inscricao { get; set; }
    }
}

