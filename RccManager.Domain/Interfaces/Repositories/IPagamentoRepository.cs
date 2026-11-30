using System;
using RccManager.Domain.Entities;

namespace RccManager.Domain.Interfaces.Repositories
{
    public interface IPagamentoRepository : IRepository<Pagamento>
    {
        Task<Pagamento> AddAsync(Pagamento p);
        Task<Pagamento> GetByInscricaoIdAsync(Guid guid);
        Task UpdateAsync(Pagamento p);
    }
}

