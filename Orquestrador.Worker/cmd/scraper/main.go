package main

import (
	"fmt"
	"regexp"
)

func main() {
	fmt.Println("Iniciando o scraper de testes...")
	emailSimulado := `OlÃ¡! Obrigado por comprar na nossa loja"
	o seu pedido jÃ¡ foi embalado, faturado e entregue a transportadora,
	Para acompanhar a entrega, utilize o cÃ³digo de rastreio dos Correios: QA824687493BR
		
		Qualquer dÃºvida, estamos Ã  disposiÃ§Ã£o.
	`
	padraoCorreios := regexp.MustCompile(`[A-Z]{2}[0-9]{9}[A-Z]{2}`)
	codigoEncontrado := padraoCorreios.FindString(emailSimulado)

	if codigoEncontrado != "" {
		fmt.Printf("Sucesso! O Scraper encontrou o cÃ³digo: %s\n", codigoEncontrado)
	} else {
		fmt.Println(" Nenhum cÃ³digo vÃ¡lido foi encontrado no e-mail.")
	}

}
