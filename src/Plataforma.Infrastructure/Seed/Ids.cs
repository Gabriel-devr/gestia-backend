namespace Plataforma.Infrastructure.Seed;

/// <summary>Ids fixos, para que links e testes não mudem a cada banco.</summary>
public static class Ids
{
    public static Guid De(int numero) => new($"00000000-0000-4000-8000-{numero:D12}");

    public static class Empresa
    {
        public static readonly Guid Aurora = De(1);
        public static readonly Guid Bosque = De(2);
        public static readonly Guid Delta = De(3);
    }

    public static class Pessoa
    {
        public static readonly Guid Carlos = De(101);
        public static readonly Guid Helena = De(102);
        public static readonly Guid Marina = De(103);
        public static readonly Guid Rafael = De(104);
        public static readonly Guid Beatriz = De(105);
        public static readonly Guid Andre = De(106);
        public static readonly Guid Camila = De(107);
        public static readonly Guid Lucas = De(108);
        public static readonly Guid Paula = De(109);
        public static readonly Guid Bruno = De(110);
        public static readonly Guid Daniela = De(111);
        public static readonly Guid Igor = De(112);
        public static readonly Guid Renata = De(113);
        public static readonly Guid Fabio = De(114);
        public static readonly Guid Tiago = De(115);
        public static readonly Guid Joao = De(116);
        public static readonly Guid Vitor = De(117);
        public static readonly Guid Eduardo = De(118);
        public static readonly Guid Silvia = De(119);
        public static readonly Guid Nelson = De(120);
        public static readonly Guid Patricia = De(121);
    }

    public static class Equipe
    {
        public static readonly Guid Juridico = De(201);
        public static readonly Guid Compras = De(202);
        public static readonly Guid Projetos = De(203);
        public static readonly Guid Jardins = De(204);
    }
}
