// Testes em série: cada classe tem a sua WebApplicationFactory (e o seu repository em memória), mas o cache
// de opções por view é um singleton de cada factory e os testes conferem contagens exatas nele.
[assembly: CollectionBehavior(DisableTestParallelization = true)]
