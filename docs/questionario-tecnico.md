# Questionário técnico

Responda às perguntas a seguir de forma objetiva e, quando possível, utilize exemplos para justificar suas respostas.

## 1. O que é orientação a objetos e quais são seus principais conceitos?

Orientação a objetos é um paradigma de programação que tem como principais conceitos a abstração, a herança, o encapsulamento e o polimorfismo.

### Abstração

A abstração é a representação de elementos do mundo real apenas com as características que são relevantes para a aplicação. A essa representação damos o nome de classe. Por exemplo, em um sistema de aluguel de carros eu posso ter:

```csharp
public class Carro
{
    public Carro(string placa, string modelo, decimal valorDiaria)
    {
        Placa = placa;
        Modelo = modelo;
        ValorDiaria = valorDiaria;
    }

    public string Placa { get; }
    public string Modelo { get; }
    public decimal ValorDiaria { get; }
    public bool Disponivel { get; private set; } = true;

    public decimal Alugar(int dias)
    {
        if (!Disponivel)
        {
            throw new InvalidOperationException("O carro já está alugado.");
        }

        Disponivel = false;
        return CalcularValor(dias);
    }

    public void EncerrarLocacao() => Disponivel = true;

    protected virtual decimal CalcularValor(int dias) => ValorDiaria * dias;
}
```

Note que temos atributos e métodos, como os métodos `Alugar` e `EncerrarLocacao`, mas não temos o método `Acelerar`, pois isso é irrelevante para a aplicação.

### Herança

As classes, por sua vez, podem ser construídas a partir de outras classes ou contratos, herdando os atributos e métodos delas. Por exemplo, um carro de luxo é um carro, mas a locação dele inclui um seguro obrigatório:

```csharp
public class CarroDeLuxo : Carro
{
    public CarroDeLuxo(string placa, string modelo, decimal valorDiaria, decimal seguroDiario)
        : base(placa, modelo, valorDiaria)
    {
        SeguroDiario = seguroDiario;
    }

    public decimal SeguroDiario { get; }

    protected override decimal CalcularValor(int dias) => base.CalcularValor(dias) + SeguroDiario * dias;
}
```

A classe `CarroDeLuxo` não precisa reescrever a placa, o modelo, o `Alugar` nem o `EncerrarLocacao`, pois já os herda de `Carro`.

### Encapsulamento

O encapsulamento é esconder os detalhes internos de um objeto e permitir que ele seja alterado apenas pelos seus próprios métodos, que garantem as regras. No exemplo, `Disponivel` tem `private set`: ninguém de fora consegue marcar o carro como disponível diretamente, apenas por meio de `Alugar` e `EncerrarLocacao`. Assim, é impossível alugar um carro que já está alugado.

### Polimorfismo

O polimorfismo é a capacidade de um mesmo método se comportar de formas diferentes conforme o objeto que o executa. No exemplo, quem chama `Alugar` não precisa saber se o carro é comum ou de luxo:

```csharp
List<Carro> frota =
[
    new Carro("ABC1D23", "Onix", 120m),
    new CarroDeLuxo("XYZ9W87", "BMW 320i", 450m, 80m)
];

foreach (var carro in frota)
{
    Console.WriteLine(carro.Alugar(3)); // 360 e 1590
}
```

O mesmo `Alugar(3)` usa o `CalcularValor` de cada classe: no carro comum é só a diária, no carro de luxo é a diária mais o seguro.

## 2. O que são chave primária e chave estrangeira e como elas se relacionam em um banco de dados?

A chave primária em um banco de dados é uma identificação única para um registro em uma tabela do banco. Já a chave estrangeira é uma chave guardada no registro de uma tabela que aponta para o registro de outra tabela; nesse caso, a chave estrangeira é a chave primária do registro referenciado na outra tabela. Esse tipo de conexão forma os relacionamentos nos bancos relacionais.

## 3. Quais critérios você utiliza para decidir se uma validação deve ocorrer no frontend, no backend ou em ambos?

Geralmente, as validações que ficam exclusivamente no front são apenas as do tipo "Tem certeza?". Se o cliente, por exemplo, clica em uma ação crítica, coloco esse tipo de validação; ou, se é algo anômalo (mas possível e permitido pelas regras de negócio), também.

Validações de segurança (autenticação e autorização) sobre o uso de um recurso, de regras de negócio, de entrada correta para a requisição (formatação) ou de consistência de informações, todos esses tipos sempre estarão no back-end e, na medida do possível, também no front como um filtro primário, contanto que isso não comprometa a segurança.

## 4. Qual é a diferença entre os métodos HTTP PUT e PATCH?

O PUT é um método para atualização completa, então recebe a entidade completa para sobrescrita. Já o PATCH é utilizado para atualizações parciais, podendo receber apenas o id da entidade e a propriedade a modificar.

## 5. Quando você utilizaria um banco de dados SQL ou NoSQL?

Sempre que existe alto relacionamento entre os dados, ou os dados forem estruturados, eu utilizo SQL. Também utilizo se precisar de ACID, mas hoje em dia bancos NoSQL já fornecem operações ACID. Um exemplo disso seria um sistema de vendas, que poderia ter um banco com as tabelas produtos, vendas e compradores. Essas tabelas se relacionam entre si e geralmente são dados estruturados.

Agora, para dados não estruturados e/ou sem nenhuma necessidade de relacionamento, um banco NoSQL pode ser ponderado.

## 6. Quais cuidados devem ser considerados ao armazenar dados sensíveis em uma aplicação?

Um cuidado básico é não armazenar esse dado de forma bruta no banco de dados, e sim criptografado com um método validado e conhecido. Além disso, as permissões de acesso a esse dado devem ser concedidas apenas a quem realmente precisa dele, e isso vale para pessoas ou serviços computacionais.

## 7. Qual é a importância de logs, monitoramento e testes em uma aplicação?

A observabilidade é importante para:

- Verificar se o sistema está funcionando e a forma como está funcionando. Como um raio-x.
- Capturar e resolver problemas antes que os clientes os notem.
- Obter dados de como a arquitetura está funcionando, usando-os para justificar uma modificação.

## 8. O que é um microsserviço e quais problemas esse modelo arquitetural pode ajudar a resolver?

Microsserviço é a divisão de uma aplicação em programas menores que rodam de forma independente. Essa arquitetura resolve alguns problemas:

- **Escala:** com o sistema dividido em microsserviços, é possível escalar apenas o serviço que está com alta carga de trabalho, sem precisar escalar um monolito como um todo.
- **Disponibilidade:** a depender do problema e da arquitetura, a indisponibilidade de um serviço não compromete o sistema como um todo.
- **Gerenciamento de equipes:** uma vez que cada microsserviço pode ter seu próprio repositório, cada equipe pode trabalhar de forma independente das outras, sem ter que resolver infindáveis conflitos.
- **Segurança:** cada microsserviço pode ter seu próprio banco e suas próprias chaves de acesso, de tal forma que, se um microsserviço for comprometido, o dano pode ser mais limitado que em um monolito.

No entanto, existem alguns problemas que essa arquitetura traz:

- **Maior complexidade:** deve-se ponderar o uso dessa arquitetura, pois será necessário, de alguma forma, administrar a comunicação entre os serviços e os possíveis problemas relacionados, como a consistência eventual. Há soluções, mas é bem mais complexo que um monolito.
- **Deploy:** embora os commits sejam independentes, o deploy de uma equipe pode quebrar os serviços clientes. Então isso deve ser mapeado e gerenciado.

## 9. Como você investigaria uma funcionalidade que está lenta para o usuário?

Primeiro, preciso entender como o fluxo de controle dessa funcionalidade se propaga, isto é: por quais serviços passa? Por quais arquivos?

Uma vez mapeado, em modo debugger, com breakpoints no começo e no fim de cada serviço, eu vejo o tempo gasto (se tiver logs, eu nem preciso fazer isso).

Dessa forma, vejo onde está a anomalia e vou repetindo o processo em um escopo cada vez menor, até achar o local do problema.

Uma vez sabendo onde, preciso saber o quê. Então analiso o código e levanto hipóteses, e vou testando até achar o problema.

## 10. Como você utiliza Git no trabalho em equipe?

Gosto do modelo Gitflow: ninguém fica codificando direto na main ou na develop, que são branches protegidas pelo sistema de PR. Em branches separadas, cada um faz suas tarefas e, ao terminar, abre um PR para a develop. Após a aprovação de 1 ou 2 revisores, o código é mergeado.
