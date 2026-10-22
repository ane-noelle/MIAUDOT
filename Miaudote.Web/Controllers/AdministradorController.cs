using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Miaudote.Web.Data;
using Miaudote.Web.Enums;
using Miaudote.Web.Models;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Miaudote.Web.Controllers;

public class AdministradorController : Controller
{
    private readonly AppDbContext _contexto;
    private readonly IWebHostEnvironment _ambiente;

    public AdministradorController(
        AppDbContext contexto,
        IWebHostEnvironment ambiente)
    {
        _contexto = contexto;
        _ambiente = ambiente;
    }

    private bool EstaLogado()
    {
        return HttpContext.Session.GetString("Administrador") == "true";
    }

    public async Task<IActionResult> Index()
    {
        if (!EstaLogado())
        {
            return RedirectToAction("Index", "Login");
        }

        ViewBag.TotalAnimais =
            await _contexto.Animais.CountAsync();

        ViewBag.Pendentes =
            await _contexto.SolicitacoesAdocao.CountAsync(
                s => s.Status == StatusSolicitacao.Pendente);

        ViewBag.Aprovadas =
            await _contexto.SolicitacoesAdocao.CountAsync(
                s => s.Status == StatusSolicitacao.Aprovada);

        ViewBag.Recusadas =
            await _contexto.SolicitacoesAdocao.CountAsync(
                s => s.Status == StatusSolicitacao.Recusada);

        return View();
    }

    public async Task<IActionResult> Mensagens()
    {
        if (!EstaLogado())
        {
            return RedirectToAction("Index", "Login");
        }

        var mensagens = await _contexto.MensagensContato
            .AsNoTracking()
            .OrderByDescending(m => m.DataEnvio)
            .ToListAsync();

        return View(mensagens);
    }

    public async Task<IActionResult> Animais()
    {
        if (!EstaLogado())
        {
            return RedirectToAction("Index", "Login");
        }

        var animais = await _contexto.Animais
            .AsNoTracking()
            .Include(a => a.Especie)
            .Include(a => a.Cidade)
            .OrderBy(a => a.Nome)
            .ToListAsync();

        return View(animais);
    }

    [HttpGet]
    public IActionResult NovoAnimal()
    {
        if (!EstaLogado())
        {
            return RedirectToAction("Index", "Login");
        }

        return View(new Animal());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(6 * 1024 * 1024)]
    public async Task<IActionResult> NovoAnimal(
        [Bind(
            "Nome,EspecieId,CidadeId,Raca,IdadeAproximadaMeses," +
            "Porte,Genero,Status,Descricao,Vacinado,Castrado")]
        Animal animal,
        IFormFile? foto)
    {
        if (!EstaLogado())
        {
            return RedirectToAction("Index", "Login");
        }

        var especieExiste = await _contexto.Especies
            .AnyAsync(e => e.Id == animal.EspecieId);

        var cidadeExiste = await _contexto.Cidades
            .AnyAsync(c => c.Id == animal.CidadeId);

        if (!especieExiste)
        {
            ModelState.AddModelError(
                nameof(Animal.EspecieId),
                "Selecione uma espécie válida.");
        }

        if (!cidadeExiste)
        {
            ModelState.AddModelError(
                nameof(Animal.CidadeId),
                "Selecione uma cidade válida.");
        }

        if (!Enum.IsDefined(typeof(PorteAnimal), animal.Porte))
        {
            ModelState.AddModelError(
                nameof(Animal.Porte),
                "Selecione um porte válido.");
        }

        if (!Enum.IsDefined(typeof(GeneroAnimal), animal.Genero))
        {
            ModelState.AddModelError(
                nameof(Animal.Genero),
                "Selecione um gênero válido.");
        }

        if (!Enum.IsDefined(typeof(StatusAnimal), animal.Status))
        {
            ModelState.AddModelError(
                nameof(Animal.Status),
                "Selecione um status válido.");
        }

        if (!ModelState.IsValid)
        {
            return View(animal);
        }

        var nomeFoto = await SalvarFotoAsync(foto);

        if (!ModelState.IsValid)
        {
            return View(animal);
        }

        animal.Id = 0;
        animal.NomeArquivoImagem = nomeFoto;
        animal.DataCadastro = DateTime.Now;
        animal.DataAtualizacao = null;
        animal.Ativo = true;

        _contexto.Animais.Add(animal);
        await _contexto.SaveChangesAsync();

        return RedirectToAction(nameof(Animais));
    }

    [HttpGet]
    public async Task<IActionResult> EditarAnimal(int id)
    {
        if (!EstaLogado())
        {
            return RedirectToAction("Index", "Login");
        }

        var animal = await _contexto.Animais
            .Include(a => a.Especie)
            .Include(a => a.Cidade)
            .FirstOrDefaultAsync(a => a.Id == id);

        if (animal == null)
        {
            return NotFound();
        }

        return View(animal);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(6 * 1024 * 1024)]
    public async Task<IActionResult> EditarAnimal(
        [Bind("Id,Nome,Raca,Descricao")] Animal animal,
        IFormFile? foto)
    {
        if (!EstaLogado())
        {
            return RedirectToAction("Index", "Login");
        }

        var animalBanco = await _contexto.Animais
            .Include(a => a.Especie)
            .Include(a => a.Cidade)
            .FirstOrDefaultAsync(a => a.Id == animal.Id);

        if (animalBanco == null)
        {
            return NotFound();
        }

        // A edição continua alterando os mesmos campos de antes.
        animalBanco.Nome = animal.Nome;
        animalBanco.Raca = animal.Raca;
        animalBanco.Descricao = animal.Descricao;

        if (!ModelState.IsValid)
        {
            return View(animalBanco);
        }

        var nomeFoto = await SalvarFotoAsync(foto);

        if (!ModelState.IsValid)
        {
            return View(animalBanco);
        }

        // Sem uma nova foto, mantém a imagem atual.
        if (nomeFoto != null)
        {
            animalBanco.NomeArquivoImagem = nomeFoto;
        }

        animalBanco.DataAtualizacao = DateTime.Now;

        await _contexto.SaveChangesAsync();

        return RedirectToAction(nameof(Animais));
    }

    [HttpGet]
public async Task<IActionResult> ExcluirAnimal(int id)
{
    if (!EstaLogado())
    {
        return RedirectToAction("Index", "Login");
    }

    var animal = await _contexto.Animais
        .AsNoTracking()
        .FirstOrDefaultAsync(a => a.Id == id);

    if (animal == null)
    {
        return NotFound();
    }

    return View(animal);
}

[HttpPost]
[ValidateAntiForgeryToken]
public async Task<IActionResult> ConfirmarExclusaoAnimal(int id)
{
    if (!EstaLogado())
    {
        return RedirectToAction("Index", "Login");
    }

    var animal = await _contexto.Animais
        .FirstOrDefaultAsync(a => a.Id == id);

    if (animal == null)
    {
        return NotFound();
    }

    animal.Ativo = false;
    animal.DataAtualizacao = DateTime.Now;

    await _contexto.SaveChangesAsync();

    return RedirectToAction(nameof(Animais));
}
    private async Task<string?> SalvarFotoAsync(IFormFile? foto)
    {
        if (foto == null)
        {
            return null;
        }

        const long tamanhoMaximo = 5 * 1024 * 1024;

        if (foto.Length == 0 || foto.Length > tamanhoMaximo)
        {
            ModelState.AddModelError(
                "foto",
                "Selecione uma imagem de até 5 MB.");

            return null;
        }

        var extensao = Path.GetExtension(foto.FileName)
            .ToLowerInvariant();

        if (extensao != ".jpg" &&
            extensao != ".jpeg" &&
            extensao != ".png")
        {
            ModelState.AddModelError(
                "foto",
                "Envie uma imagem JPG ou PNG.");

            return null;
        }

        await using var entrada = foto.OpenReadStream();
        using var memoria = new MemoryStream();

        await entrada.CopyToAsync(memoria);

        if (memoria.Length > tamanhoMaximo)
        {
            ModelState.AddModelError(
                "foto",
                "A imagem deve ter até 5 MB.");

            return null;
        }

        var dados = memoria.ToArray();

        var ehJpeg =
            dados.Length >= 3 &&
            dados[0] == 0xFF &&
            dados[1] == 0xD8 &&
            dados[2] == 0xFF;

        byte[] assinaturaPng =
        {
            0x89, 0x50, 0x4E, 0x47,
            0x0D, 0x0A, 0x1A, 0x0A
        };

        var ehPng =
            dados.Length >= assinaturaPng.Length &&
            dados.Take(assinaturaPng.Length)
                .SequenceEqual(assinaturaPng);

        var formatoValido =
            ((extensao == ".jpg" || extensao == ".jpeg") && ehJpeg) ||
            (extensao == ".png" && ehPng);

        if (!formatoValido)
        {
            ModelState.AddModelError(
                "foto",
                "O conteúdo do arquivo não corresponde a uma imagem JPG ou PNG.");

            return null;
        }

        var raiz = _ambiente.WebRootPath;

        if (string.IsNullOrWhiteSpace(raiz))
        {
            raiz = Path.Combine(
                _ambiente.ContentRootPath,
                "wwwroot");
        }

        var pasta = Path.Combine(raiz, "imagens");
        Directory.CreateDirectory(pasta);

        var extensaoFinal = ehPng ? ".png" : ".jpg";
        var nomeArquivo = Guid.NewGuid().ToString("N") + extensaoFinal;
        var caminho = Path.Combine(pasta, nomeArquivo);

        await System.IO.File.WriteAllBytesAsync(caminho, dados);

        return nomeArquivo;
    }
}