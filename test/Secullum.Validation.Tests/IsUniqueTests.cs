using System;
using System.Collections.Generic;
using System.Linq.Expressions;
using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Xunit;

namespace Secullum.Validation.Tests
{
    public class IsUniqueTests : BaseTest, IDisposable
    {
        private PeopleDbContext context = new PeopleDbContext();

        public IsUniqueTests()
        {
            context.Database.EnsureCreated();
        }

        public void Dispose()
        {
            context.Database.EnsureDeleted();
        }

        [Fact]
        public void IsUnique_GivenNewNameAndNewId_DontReturnErrors()
        {
            var person = new Person() { Id = 2, Name = "alex" };

            var errors = new Validation<Person>(person, context)
                .IsUnique(x => x.Name)
                .ToList();

            Assert.Empty(errors);
        }

        [Fact]
        public void IsUnique_GivenSameNameAndSameId_DontReturnErrors()
        {
            var person = new Person() { Id = 1, Name = "fernando" };

            var errors = new Validation<Person>(person, context)
                .IsUnique(x => x.Name)
                .ToList();

            Assert.Empty(errors);
        }

        [Fact]
        public void IsUnique_GivenNewNameAndSameId_DontReturnErrors()
        {
            var person = new Person() { Id = 1, Name = "alex" };

            var errors = new Validation<Person>(person, context)
                .IsUnique(x => x.Name)
                .ToList();

            Assert.Empty(errors);
        }

        [Fact]
        public void IsUnique_GivenNewAgeAndSameId_DontReturnErrors()
        {
            var person = new Person() { Id = 1, Age = 25 };

            var errors = new Validation<Person>(person, context)
                .IsUnique(x => x.Age)
                .ToList();

            Assert.Empty(errors);
        }

        [Fact]
        public void IsUnique_GivenEmptyAgeField_DontReturnErrors()
        {
            var person = new Person() { Id = 2, Name = "alex" };

            var errors = new Validation<Person>(person, context)
                .IsUnique(x => x.Age)
                .ToList();

            Assert.Empty(errors);
        }

        [Fact]
        public void IsUnique_GivenEmptyEmailField_DontReturnErrors()
        {
            var person = new Person() { Id = 2, Name = "alex" };

            var errors = new Validation<Person>(person, context)
                .IsUnique(x => x.Email)
                .ToList();

            Assert.Empty(errors);
        }

        [Fact]
        public void IsUnique_GivenSameNameAndNewId_ReturnError()
        {
            var person = new Person() { Id = 2, Name = "fernando" };

            var errors = new Validation<Person>(person, context)
                .IsUnique(x => x.Name)
                .ToList();

            Assert.Single(errors);
            Assert.Equal("Name", errors[0].Property);
        }

        [Fact]
        public void IsUnique_GivenInvalidExpression_ThrowsException()
        {
            var person = new Person() { Name = "fernando" };

            Assert.Throws<ArgumentException>("expression", () =>
            {
                var erros = new Validation<Person>(person, context)
                    .IsUnique(x => "")
                    .ToList();
            });
        }

        [Fact]
        public void IsUnique_NotGivenDbContext_ThrowsException()
        {
            var person = new Person() { Name = "fernando" };

            Assert.Throws<ArgumentNullException>("dbContext", () =>
            {
                var erros = new Validation<Person>(person)
                    .IsUnique(x => x.Name)
                    .ToList();
            });
        }

        // ---------------------------------------------------------------- Normalização do valor (IValidationValueNormalizer)

        // O cache de consultas do EF Core usa a expressão como chave (constantes incluídas), e a expressão capturada só é
        // registrada quando a consulta não está no cache, então cada teste usa valores únicos
        private static string NewName() => Guid.NewGuid().ToString("N");

        private static void Seed(DbContext context, params Person[] people)
        {
            context.AddRange(people);
            context.SaveChanges();
        }

        [Fact]
        public void IsUnique_GivenNormalizerAndNameWithEdgeSpacesAndExistingCleanName_ReturnError()
        {
            var context = new NormalizingPeopleDbContext();
            var name = NewName();
            Seed(context, new Person() { Id = 2, Name = name });

            var errors = new Validation<Person>(new Person() { Id = 3, Name = "  " + name + "  " }, context)
                .IsUnique(x => x.Name)
                .ToList();

            Assert.Single(errors);
            Assert.Equal("Name", errors[0].Property);

            var call = Assert.Single(context.Calls);
            Assert.Equal(typeof(Person), call.EntityType);
            Assert.Equal("Name", call.Member);
            Assert.Equal("  " + name + "  ", call.Value);
        }

        [Fact]
        public void IsUnique_GivenNormalizerAndNameEqualToLegacyNameWithEdgeSpaces_ReturnErrorOnlyForAnotherId()
        {
            // O valor original também é comparado: digitar exatamente o valor legado ainda é detectado
            var context = new NormalizingPeopleDbContext();
            var legacyName = " " + NewName() + " ";
            Seed(context, new Person() { Id = 2, Name = legacyName });

            var errorsFromSameId = new Validation<Person>(new Person() { Id = 2, Name = legacyName }, context)
                .IsUnique(x => x.Name)
                .ToList();

            var errorsFromAnotherId = new Validation<Person>(new Person() { Id = 3, Name = legacyName }, context)
                .IsUnique(x => x.Name)
                .ToList();

            Assert.Empty(errorsFromSameId);
            Assert.Single(errorsFromAnotherId);
            Assert.Equal("Name", errorsFromAnotherId[0].Property);
        }

        [Fact]
        public void IsUnique_GivenNormalizerAndNameWithEdgeSpaces_ComparesColumnWithoutFunctions()
        {
            var context = new NormalizingPeopleDbContext();
            var name = NewName();
            Seed(context, new Person() { Id = 2, Name = name });

            new Validation<Person>(new Person() { Id = 3, Name = " " + name + " " }, context)
                .IsUnique(x => x.Name)
                .ToList();

            // (x.Name == normalizado || x.Name == original) && x.Id != id, sem nenhuma função (Trim etc.) aplicada à coluna
            var query = Assert.Single(context.Queries).ToString();

            Assert.Contains("x.Name == \"" + name + "\"", query);
            Assert.Contains("x.Name == \" " + name + " \"", query);
            Assert.Contains("OrElse", query);
            Assert.DoesNotContain("Trim", query);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void IsUnique_GivenNormalizerAndNullEmptyOrWhitespaceName_DontQuery(string name)
        {
            var context = new NormalizingPeopleDbContext();
            Seed(context, new Person() { Id = 2, Name = "" });

            var errors = new Validation<Person>(new Person() { Id = 3, Name = name }, context)
                .IsUnique(x => x.Name)
                .ToList();

            Assert.Empty(errors);
            Assert.Empty(context.Queries);
        }

        [Fact]
        public void IsUnique_GivenNormalizerReturningNull_ComparesOriginalValue()
        {
            var context = new NormalizingPeopleDbContext() { Normalizer = value => null };
            var name = NewName();
            Seed(context, new Person() { Id = 2, Name = name });

            var errors = new Validation<Person>(new Person() { Id = 3, Name = name }, context)
                .IsUnique(x => x.Name)
                .ToList();

            Assert.Single(errors);
        }

        [Fact]
        public void IsUnique_GivenNormalizerAndNestedMember_DontCallNormalizer()
        {
            // A Validation avalia a expressão no alvo, então o Parent precisa existir
            // (senão já falha hoje com NullReferenceException)
            var context = new NormalizingPeopleDbContext();
            var target = new Node() { Id = 1, Name = "x", Parent = new Node() { Id = 5, Name = " p " } };

            var errors = new Validation<Node>(target, context)
                .IsUnique(x => x.Parent.Name)
                .ToList();

            Assert.Empty(errors);
            Assert.Empty(context.Calls);
        }

        [Fact]
        public void CollectionValidation_IsUnique_GivenNormalizer_UsesNormalizerFromContext()
        {
            var context = new NormalizingPeopleDbContext();
            var name = NewName();
            Seed(context, new Person() { Id = 2, Name = name });

            var people = new List<Person>()
            {
                new Person() { Id = 10, Name = " " + name + " " },
                new Person() { Id = 11, Name = NewName() }
            };

            var errors = new CollectionValidation<Person>(people, context)
                .IsUnique(x => x.Name)
                .ToList();

            Assert.Single(errors[0]);
            Assert.Equal("Name", errors[0][0].Property);
            Assert.Empty(errors[1]);
            Assert.Equal(2, context.Calls.Count);
        }

        [Fact]
        public void IsUnique_GivenContextWithoutNormalizerAndNameWithEdgeSpaces_KeepsPreviousBehavior()
        {
            var context = new UniquePeopleDbContext();
            var name = NewName();
            Seed(context, new Person() { Id = 2, Name = name });

            var errors = new Validation<Person>(new Person() { Id = 3, Name = " " + name + " " }, context)
                .IsUnique(x => x.Name)
                .ToList();

            Assert.Empty(errors);
        }

        // DbContext que NÃO implementa o IValidationValueNormalizer. Cada instância tem o seu próprio banco em memória
        // (nome único), então os testes não compartilham dados e não precisam apagar o banco.
        public class UniquePeopleDbContext : DbContext
        {
            private readonly string databaseName = Guid.NewGuid().ToString();

            public List<Expression> Queries { get; } = new List<Expression>();

            public DbSet<Person> People { get; set; }

            public DbSet<Node> Nodes { get; set; }

            protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
            {
                optionsBuilder
                    .UseInMemoryDatabase(databaseName)
                    .AddInterceptors(QueryCaptureInterceptor.Instance);
            }
        }

        // DbContext que implementa o IValidationValueNormalizer: registra cada chamada e apara o valor (configurável)
        public class NormalizingPeopleDbContext : UniquePeopleDbContext, IValidationValueNormalizer
        {
            public List<(Type EntityType, string Member, string Value)> Calls { get; } = new List<(Type, string, string)>();

            public Func<string, string> Normalizer { get; set; } = value => value.Trim();

            public string Normalize(Type entityType, MemberInfo member, string value)
            {
                Calls.Add((entityType, member.Name, value));

                return Normalizer(value);
            }
        }

        // Guarda a expressão de cada consulta compilada pelo EF Core. Só roda quando a consulta ainda não está no
        // cache do EF Core, então os testes usam valores únicos (Guid) em cada consulta.
        public class QueryCaptureInterceptor : IQueryExpressionInterceptor
        {
            public static readonly QueryCaptureInterceptor Instance = new QueryCaptureInterceptor();

            public Expression QueryCompilationStarting(Expression queryExpression, QueryExpressionEventData eventData)
            {
                if (eventData.Context is UniquePeopleDbContext context)
                {
                    context.Queries.Add(queryExpression);
                }

                return queryExpression;
            }
        }

        // Entidade com propriedade de navegação, usada para testar expressões aninhadas (x => x.Parent.Name)
        public class Node
        {
            public int Id { get; set; }
            public string Name { get; set; }
            public Node Parent { get; set; }
        }
    }
}
