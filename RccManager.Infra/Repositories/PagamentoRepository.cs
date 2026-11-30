using System;
using Microsoft.EntityFrameworkCore;
using RccManager.Domain.Entities;
using RccManager.Domain.Interfaces.Repositories;
using RccManager.Infra.Context;

namespace RccManager.Infra.Repositories
{
    public class PagamentoRepository : BaseRepository<Pagamento>,  IPagamentoRepository
    {
        private readonly DbSet<Pagamento> dbSet;

        

        public PagamentoRepository(AppDbContext _context) : base(_context)
        {
            dbSet = _context.Set<Pagamento>();
        }

        public async Task<Pagamento> AddAsync(Pagamento p)
        {
            try
            {
                dbSet.Add(p);
                await context.SaveChangesAsync();
                return p;
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex.Message);
                throw;
            }
        }

        public async Task<Pagamento> GetByInscricaoIdAsync(Guid guid)
        {
            return await dbSet.Where(x => x.InscricaoId == guid)
                 .OrderByDescending(x => x.CreatedAt)
                 .FirstOrDefaultAsync();
        }

        public async Task UpdateAsync(Pagamento p)
        {

            try
            {
                dbSet.Update(p);
                await context.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex.Message);
                throw;
            } 
        }
    }
}

