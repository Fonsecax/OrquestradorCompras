package main

import (
	"bytes"
	"context"
	"encoding/json"
	"fmt"
	"log"
	"net/http"
	"os"
	"strings"

	"golang.org/x/oauth2"
	"golang.org/x/oauth2/google"
	"google.golang.org/api/gmail/v1"
	"google.golang.org/api/option"
)

type LoginRequest struct {
	Email    string `json:"email"`
	Password string `json:"password"`
}

type LoginResponse struct {
	Token string `json:"token"` // Ajuste "token" para o nome exato do campo que sua API retorna
}

func obterTokenDaAPI(authUrl, email, senha string) string {
	payload := LoginRequest{
		Email:    email,
		Password: senha,
	}
	jsonValue, _ := json.Marshal(payload)

	resp, err := http.Post(authUrl, "application/json", bytes.NewBuffer(jsonValue))
	if err != nil {
		log.Fatalf("Erro ao tentar conectar no AuthController: %v", err)
	}
	defer resp.Body.Close()

	if resp.StatusCode != 200 {
		log.Fatalf("Falha no login do Worker. Status Code: %d", resp.StatusCode)
	}

	var loginResp LoginResponse
	json.NewDecoder(resp.Body).Decode(&loginResp)

	return loginResp.Token
}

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
	fmt.Printf("VÃ¡ para o link no navegador, autorize e digite o cÃ³digo aqui: \n\n%v\n\nCÃ³digo: ", authURL)

	var authCode string
	if _, err := fmt.Scan(&authCode); err != nil {
		log.Fatalf("NÃ£o foi possÃ­vel ler o cÃ³digo: %v", err)
	}

	tok, err := config.Exchange(context.TODO(), authCode)
	if err != nil {
		log.Fatalf("NÃ£o foi possÃ­vel recuperar o token: %v", err)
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
	f, err := os.OpenFile(path, os.O_RDWR|os.O_CREATE|os.O_TRUNC, 0600)
	if err != nil {
		log.Fatalf("NÃ£o foi possÃ­vel armazenar o token: %v", err)
	}
	defer f.Close()
	json.NewEncoder(f).Encode(token)
}

func headerValue(msg *gmail.Message, name string) string {
	for _, header := range msg.Payload.Headers {
		if strings.EqualFold(header.Name, name) {
			return header.Value
		}
	}
	return ""
}

func main() {
	apiBaseUrl := os.Getenv("ORQUESTRADOR_API_URL")
	if apiBaseUrl == "" {
		apiBaseUrl = "http://localhost:5190"
	}
	authUrl := apiBaseUrl + "/api/auth/login"
	fmt.Println("Autenticando Worker na API C#...")
	email := os.Getenv("ORQUESTRADOR_EMAIL")
	senha := os.Getenv("ORQUESTRADOR_PASSWORD")
	if email == "" || senha == "" {
		log.Fatal("ORQUESTRADOR_EMAIL e ORQUESTRADOR_PASSWORD devem ser configurados")
	}
	meuTokenJwt := obterTokenDaAPI(authUrl, email, senha)
	fmt.Println("âœ… Token C# obtido com sucesso!")

	ctx := context.Background()
	b, err := os.ReadFile("cmd/scraper/credentials.json")
	if err != nil {
		log.Fatalf("NÃ£o foi possÃ­vel ler o arquivo credentials.json: %v", err)
	}

	config, err := google.ConfigFromJSON(b, gmail.GmailReadonlyScope)
	if err != nil {
		log.Fatalf("Erro ao fazer o parse das credenciais do Google: %v", err)
	}

	client := getClient(config)
	srv, err := gmail.NewService(ctx, option.WithHTTPClient(client))
	if err != nil {
		log.Fatalf("Erro ao recuperar o cliente do Gmail: %v", err)
	}

	fmt.Println("Varrendo a caixa de entrada...")
	user := "me"
	req := srv.Users.Messages.List(user).Q("newer_than:30d (pedido OR envio OR entrega OR rastreio OR compra)").MaxResults(50)
	r, err := req.Do()
	if err != nil {
		log.Fatalf("Erro ao buscar mensagens: %v", err)
	}

	if len(r.Messages) == 0 {
		fmt.Println("Nenhuma mensagem encontrada no Gmail.")
		return
	}

	encontrouAlgum := false
	apiUrlPacotes := apiBaseUrl + "/api/importacao/email"

	for _, m := range r.Messages {
		msg, err := srv.Users.Messages.Get(user, m.Id).Do()
		if err != nil {
			continue
		}

		assunto := headerValue(msg, "Subject")
		remetente := headerValue(msg, "From")
		classificacao := ClassifyEmail(assunto, msg.Snippet, remetente)
		codigo := ExtractTrackingCode(msg.Snippet + " " + assunto)

		if codigo != "" && (classificacao == EmailShipping || classificacao == EmailDelivery) {
			fmt.Printf("\nðŸ“¦ ALERTA DE PACOTE! | CÃ³digo: %s | (Email ID: %s)\n", codigo, msg.Id)
			encontrouAlgum = true

			payload := map[string]string{
				"externalId":     msg.Id,
				"remetente":      remetente,
				"assunto":        assunto,
				"codigoRastreio": codigo,
				"loja":           remetente,
				"descricao":      "Capturado automaticamente via e-mail",
				"tipo":           string(classificacao),
			}
			jsonValue, _ := json.Marshal(payload)

			reqHttp, err := http.NewRequest("POST", apiUrlPacotes, bytes.NewBuffer(jsonValue))
			if err != nil {
				fmt.Printf("   âŒ Erro ao montar a requisiÃ§Ã£o HTTP: %v\n", err)
				continue
			}

			reqHttp.Header.Set("Content-Type", "application/json")
			reqHttp.Header.Set("Authorization", "Bearer "+meuTokenJwt)

			fmt.Printf("   -> Enviando requisiÃ§Ã£o para o Orquestrador...\n")
			clientHttp := &http.Client{}
			resp, err := clientHttp.Do(reqHttp)

			if err != nil {
				fmt.Printf("   âŒ Falha ao conectar com a API: %v\n", err)
			} else {
				if resp.StatusCode == 200 || resp.StatusCode == 201 {
					fmt.Printf("   âœ… Sucesso! API salvou o pacote. Status: %d\n", resp.StatusCode)
				} else if resp.StatusCode == 401 {
					fmt.Printf("   â›” Acesso Negado (401)! O Token JWT Ã© invÃ¡lido ou expirou.\n")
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
