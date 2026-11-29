using Catalog.Api.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Catalog.Api.Data.ConfigEntities
{
    public sealed class CategoryEttConf : IEntityTypeConfiguration<CategoryEntity>
    {
        public void Configure(EntityTypeBuilder<CategoryEntity> builder)
        {
            builder.ToTable("categoria");
            builder.HasKey(p => p.Id);
            builder.Property(p => p.Id)
                .HasColumnName("id")
                .ValueGeneratedOnAdd();

            builder.Property(p => p.Name)
                .HasColumnName("nome")
                .HasMaxLength(100)
                .IsRequired(true);

            builder.Property(p => p.Description)
                .HasColumnName("descricao")
                .HasMaxLength(500)
                .IsRequired(true);

            builder.Property(p => p.ParentCategoryId)
                .HasColumnName("categoria_pai")
                .IsRequired(false);

            builder.HasOne(p => p.ParentCategory)
                .WithMany(c => c.SubCategories)
                .HasForeignKey(p => p.ParentCategoryId)
                .HasConstraintName("FK_categoria_categoriaPai")
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Restrict);

            // Nome unico POR PAI: "Acessorios" pode existir em "Masculino" e em
            // "Feminino", mas nao duas vezes no mesmo nivel.
            // - AreNullsDistinct(false) => NULLS NOT DISTINCT (Postgres 15+):
            //   sem isso, duas categorias RAIZ (pai NULL) com o mesmo nome
            //   passariam, porque por padrao NULL <> NULL em indice unico.
            // - categoria_pai na frente: o indice tambem serve "filhas de X" e a
            //   FK, entao o EF dispensa o IX_categoria_categoria_pai.
            // - Sensivel a maiusculas ("Roupas" <> "roupas"); para ignorar caixa
            //   seria preciso um indice por lower(nome) via SQL na migration.
            builder.HasIndex(p => new { p.ParentCategoryId, p.Name })
                .IsUnique(true)
                .AreNullsDistinct(false)
                .HasDatabaseName("IX_categoria_pai_nome");
        }
    }
}
