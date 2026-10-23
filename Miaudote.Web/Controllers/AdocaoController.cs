using System;
using System.Threading.Tasks;
using Miaudote.Web.Data;
using Miaudote.Web.Enums;
using Miaudote.Web.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Miaudote.Web.Controllers;

public class AdocaoController : Controller
{
    private readonly AppDbContext _contexto;

    public AdocaoController(AppDbContext contexto)
    {
        _contexto = contexto;
    }

    private bool EstaLogado()
    {
        return HttpContext.Session.GetString("Administrador") == "true";
    }

    [HttpGet]
    public async Task<IActionResult> Solicitar(int id)
    {
        var animal = await _contexto.Animais
            .AsNoTracking()
            .Include(a => a.Especie)
            .Include(a => a.Cidade)
            .FirstOrDefaultAsync(a =>
                a.Id == id &&
                a.Ativo &&
                a.Status == StatusAnimal.Disponivel);

        if (animal == null)
        {
            return NotFound();
        }

        var solicitacao = new SolicitacaoAdocao
        {
            AnimalId = animal.Id,
            Animal = animal
        };

        return View(solicitacao);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Solicitar(
        [Bind(
            "AnimalId,NomeCompleto,Email,Telefone," +
            "Cidade,Endereco,MotivoAdocao")]
        SolicitacaoAdocao solicitacao)
    {
        var animal = await _contexto.Animais
            .AsNoTracking()
            .Include(a => a.Especie)
            .Include(a => a.Cidade)
            .FirstOrDefaultAsync(a =>
                a.Id == solicitacao.AnimalId &&
                a.Ativo &&
                a.Status == StatusAnimal.Disponivel);

        if (animal == null)
        {
            return NotFound();
        }

        if (!ModelState.IsValid)
        {
            solicitacao.Animal = animal;

            return View(solicitacao);
        }

        // Estes valores são definidos pelo servidor,
        // não pelo formulário público.
        solicitacao.Id = 0;
        solicitacao.Animal = null;
        solicitacao.Status = StatusSolicitacao.Pendente;
        solicitacao.DataSolicitacao = DateTime.Now;
        solicitacao.DataAtualizacao = null;
        solicitacao.ObservacaoAdministrativa = null;

        _contexto.SolicitacoesAdocao.Add(solicitacao);

        await _contexto.SaveChangesAsync();

        TempData["Sucesso"] =
    "Solicitação enviada com sucesso! " +
    "A equipe responsável analisará seu pedido e enviará " +
    "a resposta para o e-mail informado. " +
    "As próximas etapas serão combinadas por e-mail.";

        return RedirectToAction(
            nameof(Solicitar),
            new { id = solicitacao.AnimalId });
    }

    [HttpGet]
    [ResponseCache(
        Duration = 0,
        Location = ResponseCacheLocation.None,
        NoStore = true)]
    public async Task<IActionResult> Solicitacoes()
    {
        if (!EstaLogado())
        {
            return RedirectToAction("Index", "Login");
        }

        var solicitacoes = await _contexto.SolicitacoesAdocao
            .AsNoTracking()
            .Include(s => s.Animal)
            .OrderByDescending(s => s.DataSolicitacao)
            .ToListAsync();

        return View(solicitacoes);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Aprovar(int id)
    {
        if (!EstaLogado())
        {
            return RedirectToAction("Index", "Login");
        }

        var solicitacao = await _contexto.SolicitacoesAdocao
            .FirstOrDefaultAsync(s => s.Id == id);

        if (solicitacao == null)
        {
            return NotFound();
        }

        solicitacao.Status = StatusSolicitacao.Aprovada;
        solicitacao.DataAtualizacao = DateTime.Now;

        await _contexto.SaveChangesAsync();

        TempData["SucessoAdministrativo"] =
            "Solicitação aprovada.";

        return RedirectToAction(nameof(Solicitacoes));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Recusar(int id)
    {
        if (!EstaLogado())
        {
            return RedirectToAction("Index", "Login");
        }

        var solicitacao = await _contexto.SolicitacoesAdocao
            .FirstOrDefaultAsync(s => s.Id == id);

        if (solicitacao == null)
        {
            return NotFound();
        }

        solicitacao.Status = StatusSolicitacao.Recusada;
        solicitacao.DataAtualizacao = DateTime.Now;

        await _contexto.SaveChangesAsync();

        TempData["SucessoAdministrativo"] =
            "Solicitação recusada.";

        return RedirectToAction(nameof(Solicitacoes));
    }
}