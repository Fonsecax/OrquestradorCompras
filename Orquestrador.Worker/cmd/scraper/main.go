package main

import (
	"bytes"
	"context"
	"encoding/json"
	"fmt"
	"log"
	"net/http"
	"os"
	"regexp"

	"golang.org/x/oauth2"
	"golang.org/x/oauth2/google"
	"google.golang.org/api/gmail/v1"
	"google.golang.org/api/option"
)

// Pede o token na web, salva e retorna o cliente HTTP
func getClient(config *oauth2.Config) *http.Client {
	tokFile := "cmd/scraper/token.json"
	tok, err := tokenFromFile(tokFile)
	if err != nil {
		tok = getTokenFromWeb(config)
		saveToken(tokFile, tok)
	}
	return config.Client(context.Background(), tok)
}

// Abre o navegador e pede para o usuÃ¡rio colar o cÃ³digo de autorizaÃ§Ã£o
func getTokenFromWeb(config *oauth2.Config) *oauth2.Token {
	authURL := config.AuthCodeURL("state-token", oauth2.AccessTypeOffline)
	fmt.Printf("VÃ¡ para o seguinte link no seu navegador, autorize o app e digite o "+
		"cÃ³digo de autorizaÃ§Ã£o aqui: \n\n%v\n\nCÃ³digo: ", authURL)

	var authCode string
	if _, err := fmt.Scan(&authCode); err != nil {
		log.Fatalf("NÃ£o foi possÃ­vel ler o cÃ³digo de autorizaÃ§Ã£o: %v", err)
	}

	tok, err := config.Exchange(context.TODO(), authCode)
	if err != nil {
		log.Fatalf("NÃ£o foi possÃ­vel recuperar o token da web: %v", err)
	}
	return tok
}

// LÃª o token de um arquivo local
func tokenFromFile(file string) (*oauth2.Token, error) {
	f, err := os.Open(file)
	if err != nil {
		return nil, err
	}
	defer f.Close()
	tok := &oauth2.Token{}
	err = json.NewDecoder(f).Decode(tok)
	return tok, err
}

// Salva o token em um arquivo local para os prÃ³ximos acessos
func saveToken(path string, token *oauth2.Token) {
	fmt.Printf("Salvando o arquivo de credenciais em: %s\n", path)
	f, err := os.OpenFile(path, os.O_RDWR|os.O_CREATE|os.O_TRUNC, 0600)
	if err != nil {
		log.Fatalf("NÃ£o foi possÃ­vel armazenar o token oauth: %v", err)
	}
	defer f.Close()
	json.NewEncoder(f).Encode(token)
}

func main() {
	ctx := context.Background()
	b, err := os.ReadFile("cmd/scraper/credentials.json")
	if err != nil {
		log.Fatalf("NÃ£o foi possÃ­vel ler o arquivo credentials.json: %v", err)
	}

	config, err := google.ConfigFromJSON(b, gmail.GmailReadonlyScope)
	if err != nil {
		log.Fatalf("NÃ£o foi possÃ­vel fazer o parse do arquivo para config: %v", err)
	}

	client := getClient(config)

	srv, err := gmail.NewService(ctx, option.WithHTTPClient(client))
	if err != nil {
		log.Fatalf("NÃ£o foi possÃ­vel recuperar o cliente do Gmail: %v", err)
	}

	fmt.Println("ConexÃ£o estabelecida! Varrendo a caixa de entrada...")

	padraoCorreios := regexp.MustCompile(`[A-Z]{2}[0-9]{9}[A-Z]{2}`)

	user := "me"
	req := srv.Users.Messages.List(user).MaxResults(10)
	r, err := req.Do()
	if err != nil {
		log.Fatalf("Erro ao buscar mensagens: %v", err)
	}

	if len(r.Messages) == 0 {
		fmt.Println("Nenhuma mensagem encontrada.")
		return
	}

	encontrouAlgum := false

	// A URL da sua API em C# (VocÃª vai precisar ajustar a porta e a rota correta)
	apiUrl := "http://localhost:5000/api/pacotes"

	for _, m := range r.Messages {
		msg, err := srv.Users.Messages.Get(user, m.Id).Do()
		if err != nil {
			log.Printf("Erro ao ler a mensagem %s: %v\n", m.Id, err)
			continue
		}

		codigo := padraoCorreios.FindString(msg.Snippet)

		if codigo != "" {
			fmt.Printf("\nðŸ“¦ ALERTA DE PACOTE! | CÃ³digo: %s | (Email ID: %s)\n", codigo, msg.Id)
			encontrouAlgum = true

			// Monta o corpo da requisiÃ§Ã£o em JSON (adapte as chaves conforme o seu modelo em C#)
			payload := map[string]string{
				"codigoRastreio": codigo,
			}
			jsonValue, _ := json.Marshal(payload)

			fmt.Printf("   -> Enviando requisiÃ§Ã£o para o Orquestrador...\n")
			resp, err := http.Post(apiUrl, "application/json", bytes.NewBuffer(jsonValue))

			if err != nil {
				fmt.Printf("   âŒ Falha ao conectar com a API: %v\n", err)
			} else {
				if resp.StatusCode == 200 || resp.StatusCode == 201 {
					fmt.Printf("   âœ… Sucesso! API retornou Status %d\n", resp.StatusCode)
				} else {
					fmt.Printf("   âš ï¸ API rejeitou o pacote. Status: %d\n", resp.StatusCode)
				}
				resp.Body.Close()
			}
		}
	}

	if !encontrouAlgum {
		fmt.Println("Nenhum cÃ³digo de rastreio encontrado nos Ãºltimos 10 e-mails.")
	}
}
