using System;
using System.Reflection;

namespace Secullum.Validation
{
    /// <summary>
    /// Permite normalizar valores antes da comparação de unicidade.
    /// Implementações são opcionais; sem elas, a validação mantém o comportamento original.
    /// </summary>
    public interface IValidationValueNormalizer
    {
        /// <summary>
        /// Retorna o valor normalizado para o membro informado.
        /// </summary>
        /// <param name="entityType">Tipo da entidade validada.</param>
        /// <param name="member">Membro que está sendo validado.</param>
        /// <param name="value">Valor recebido, não nulo nem vazio.</param>
        /// <returns>
        /// Valor normalizado ou <see langword="null"/> para utilizar o valor original.
        /// </returns>
        string Normalize(Type entityType, MemberInfo member, string value);
    }
}
