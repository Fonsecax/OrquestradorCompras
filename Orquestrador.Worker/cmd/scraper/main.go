package main

import (
	"bufio"
	"bytes"
	"context"
	"crypto/rand"
	"encoding/hex"
	"encoding/json"
	"errors"
	"fmt"
	"log"
	"net/http"
	"net/url"
	"os"
	"path/filepath"
	"strconv"
	"strings"
	"time"

	"golang.org/x/oauth2"
	"golang.org/x/oauth2/google"
	"google.golang.org/api/gmail/v1"
	"google.golang.org/api/googleapi"
	"google.golang.org/api/option"
)

const gmailQueryTerms = "(pedido OR envio OR entrega OR rastreio OR compra)"

func envOrDefault(name, fallback string) string {
	if value := strings.TrimSpace(os.Getenv(name)); value != "" {
		return value
	}
	return fallback
}

func isInteractive() bool {
	info, err := os.Stdin.Stat()
	if err != nil {
		return false
	}
	return info.Mode()&os.ModeCharDevice != 0
}

func randomState() string {
	buffer := make([]byte, 16)
	if _, err := rand.Read(buffer); err != nil {
		return "orquestrador-state"
	}
	return hex.EncodeToString(buffer)
}

// savingTokenSource persiste automaticamente tokens renovados pelo OAuth2,
// mantendo o refresh token disponível para as próximas execuções do timer.
type savingTokenSource struct {
	base     oauth2.TokenSource
	path     string
	lastSeen *oauth2.Token
}

func (s *savingTokenSource) Token() (*oauth2.Token, error) {
	token, err := s.base.Token()
	if err != nil {
		return nil, err
	}
	if s.lastSeen == nil || token.AccessToken != s.lastSeen.AccessToken || token.RefreshToken != s.lastSeen.RefreshToken {
		if err := saveToken(s.path, token); err != nil {
			log.Printf("Aviso: não foi possível salvar o token renovado em %s: %v", s.path, err)
		} else {
			s.lastSeen = token
		}
	}
	return token, nil
}

// getClient carrega o token do disco ou, em modo interativo, inicia o fluxo OAuth.
func getClient(ctx context.Context, config *oauth2.Config, tokenPath string, allowInteractive bool) (*http.Client, error) {
	token, err := tokenFromFile(tokenPath)
	if err != nil {
		if !allowInteractive {
			return nil, fmt.Errorf("token OAuth não encontrado em %s; execute `scraper auth` uma vez em um terminal interativo", tokenPath)
		}
		if !isInteractive() {
			return nil, fmt.Errorf("token OAuth não encontrado em %s e o terminal não é interativo; execute `scraper auth` manualmente", tokenPath)
		}
		token, err = getTokenFromWeb(config)
		if err != nil {
			return nil, err
		}
		if err := saveToken(tokenPath, token); err != nil {
			return nil, err
		}
	}
	base := config.TokenSource(ctx, token)
	source := &savingTokenSource{base: base, path: tokenPath, lastSeen: token}
	return oauth2.NewClient(ctx, source), nil
}

// extractAuthCode aceita o valor do parâmetro code= ou a URL completa para a
// qual o Google redireciona o navegador (http://localhost/?code=...).
func extractAuthCode(input string) (string, error) {
	value := strings.TrimSpace(input)
	if value == "" {
		return "", fmt.Errorf("código de autorização vazio")
	}
	if strings.HasPrefix(value, "http://") || strings.HasPrefix(value, "https://") {
		parsed, err := url.Parse(value)
		if err != nil {
			return "", fmt.Errorf("URL de retorno inválida: %w", err)
		}
		if providerError := parsed.Query().Get("error"); providerError != "" {
			return "", fmt.Errorf("autorização recusada pelo Google: %s", providerError)
		}
		code := parsed.Query().Get("code")
		if code == "" {
			return "", fmt.Errorf("a URL colada não contém o parâmetro code=")
		}
		return code, nil
	}
	value = strings.TrimPrefix(value, "code=")
	if strings.Contains(value, "%") {
		if decoded, err := url.QueryUnescape(value); err == nil {
			value = decoded
		}
	}
	return value, nil
}

func getTokenFromWeb(config *oauth2.Config) (*oauth2.Token, error) {
	authURL := config.AuthCodeURL(randomState(), oauth2.AccessTypeOffline, oauth2.ApprovalForce)
	fmt.Printf("1) Abra este link no navegador e autorize o acesso somente leitura ao Gmail:\n\n%v\n\n", authURL)
	fmt.Printf("2) Depois de autorizar, o navegador vai redirecionar para uma URL parecida com\n")
	fmt.Printf("   http://localhost/?code=...&scope=...\n")
	fmt.Printf("   É normal a página dar erro de conexão; o que importa é a URL na barra de endereços.\n")
	fmt.Printf("3) Copie a URL completa da barra de endereços (ou só o valor de code=) e cole aqui.\n\nCódigo ou URL: ")

	reader := bufio.NewReader(os.Stdin)
	line, err := reader.ReadString('\n')
	if err != nil && line == "" {
		return nil, fmt.Errorf("não foi possível ler o código de autorização: %w", err)
	}
	authCode, err := extractAuthCode(line)
	if err != nil {
		return nil, err
	}

	token, err := config.Exchange(context.Background(), authCode)
	if err != nil {
		return nil, fmt.Errorf("não foi possível recuperar o token: %w", err)
	}
	if token.RefreshToken == "" {
		return nil, fmt.Errorf("o Google não retornou refresh token; revogue o acesso do app na conta Google e autorize novamente")
	}
	return token, nil
}

func tokenFromFile(file string) (*oauth2.Token, error) {
	f, err := os.Open(file)
	if err != nil {
		return nil, err
	}
	defer f.Close()
	token := &oauth2.Token{}
	err = json.NewDecoder(f).Decode(token)
	return token, err
}

func saveToken(path string, token *oauth2.Token) error {
	if dir := filepath.Dir(path); dir != "" && dir != "." {
		if err := os.MkdirAll(dir, 0700); err != nil {
			return fmt.Errorf("não foi possível criar o diretório do token: %w", err)
		}
	}
	f, err := os.OpenFile(path, os.O_RDWR|os.O_CREATE|os.O_TRUNC, 0600)
	if err != nil {
		return fmt.Errorf("não foi possível armazenar o token: %w", err)
	}
	defer f.Close()
	return json.NewEncoder(f).Encode(token)
}

func headerValue(msg *gmail.Message, name string) string {
	if msg.Payload == nil {
		return ""
	}
	for _, header := range msg.Payload.Headers {
		if strings.EqualFold(header.Name, name) {
			return header.Value
		}
	}
	return ""
}

func buildGmailQuery(state syncState) string {
	if state.LastSuccessfulSync.IsZero() {
		return "newer_than:30d " + gmailQueryTerms
	}
	// O Gmail aceita after: com granularidade de dia; voltamos um dia para
	// sobrepor fusos/atrasos e filtramos pelo internalDate exato abaixo.
	startDate := state.LastSuccessfulSync.UTC().AddDate(0, 0, -1).Format("2006/01/02")
	return fmt.Sprintf("after:%s %s", startDate, gmailQueryTerms)
}

func isRateLimitError(err error) bool {
	if err == nil {
		return false
	}
	var apiErr *googleapi.Error
	if errors.As(err, &apiErr) {
		if apiErr.Code == http.StatusTooManyRequests {
			return true
		}
		if apiErr.Code == http.StatusForbidden {
			for _, item := range apiErr.Errors {
				switch item.Reason {
				case "rateLimitExceeded", "userRateLimitExceeded", "quotaExceeded":
					return true
				}
			}
			body := strings.ToLower(apiErr.Body)
			if strings.Contains(body, "ratelimitexceeded") || strings.Contains(body, "rate_limit_exceeded") || strings.Contains(body, "quota") {
				return true
			}
		}
	}
	message := strings.ToLower(err.Error())
	return strings.Contains(message, "ratelimitexceeded") ||
		strings.Contains(message, "rate_limit_exceeded") ||
		strings.Contains(message, "quota exceeded")
}

// withRetry espera e tenta novamente quando o Gmail responde que a cota por
// minuto foi excedida, em vez de abandonar imediatamente a mensagem.
func withRetry(description string, operation func() error) error {
	delays := []time.Duration{10 * time.Second, 20 * time.Second, 40 * time.Second}
	var err error
	for attempt := 0; attempt <= len(delays); attempt++ {
		err = operation()
		if err == nil || !isRateLimitError(err) {
			return err
		}
		if attempt == len(delays) {
			break
		}
		log.Printf("Aviso: cota do Gmail excedida em %s; aguardando %s para tentar novamente (%d/%d)...",
			description, delays[attempt], attempt+1, len(delays))
		time.Sleep(delays[attempt])
	}
	return err
}

func listAllMessages(srv *gmail.Service, user, query string, requestDelay time.Duration) ([]*gmail.Message, error) {
	var messages []*gmail.Message
	pageToken := ""
	for {
		call := srv.Users.Messages.List(user).Q(query).MaxResults(100)
		if pageToken != "" {
			call = call.PageToken(pageToken)
		}
		var response *gmail.ListMessagesResponse
		if err := withRetry("listagem de mensagens", func() error {
			var listErr error
			response, listErr = call.Do()
			return listErr
		}); err != nil {
			return nil, err
		}
		messages = append(messages, response.Messages...)
		if response.NextPageToken == "" {
			return messages, nil
		}
		pageToken = response.NextPageToken
		if requestDelay > 0 {
			time.Sleep(requestDelay)
		}
	}
}

type syncReport struct {
	Sucesso              bool      `json:"sucesso"`
	Mensagem             string    `json:"mensagem"`
	MensagensEncontradas int       `json:"mensagensEncontradas"`
	Importados           int       `json:"importados"`
	Erros                int       `json:"erros"`
	ExecutadoEm          time.Time `json:"executadoEm"`
}

func postSyncStatus(apiBaseURL, integrationKey string, report syncReport) {
	if integrationKey == "" {
		return
	}
	body, err := json.Marshal(report)
	if err != nil {
		return
	}
	request, err := http.NewRequest("POST", strings.TrimRight(apiBaseURL, "/")+"/api/importacao/sync-status", bytes.NewReader(body))
	if err != nil {
		return
	}
	request.Header.Set("Content-Type", "application/json")
	request.Header.Set("X-Email-Ingestion-Key", integrationKey)
	client := &http.Client{Timeout: 10 * time.Second}
	response, err := client.Do(request)
	if err != nil {
		log.Printf("Aviso: não foi possível reportar o status da sincronização: %v", err)
		return
	}
	defer response.Body.Close()
	if response.StatusCode >= 300 {
		log.Printf("Aviso: API recusou o status da sincronização (HTTP %d)", response.StatusCode)
	}
}

func authenticate(credentialsPath, tokenPath string) error {
	config, err := loadOAuthConfig(credentialsPath)
	if err != nil {
		return err
	}
	ctx := context.Background()
	client, err := getClient(ctx, config, tokenPath, true)
	if err != nil {
		return err
	}
	srv, err := gmail.NewService(ctx, option.WithHTTPClient(client))
	if err != nil {
		return err
	}
	profile, err := srv.Users.GetProfile("me").Do()
	if err != nil {
		return fmt.Errorf("token inválido ou sem permissão de leitura do Gmail: %w", err)
	}
	fmt.Printf("Gmail autenticado com sucesso para %s. Token salvo em %s.\n", profile.EmailAddress, tokenPath)
	return nil
}

func loadOAuthConfig(credentialsPath string) (*oauth2.Config, error) {
	data, err := os.ReadFile(credentialsPath)
	if err != nil {
		return nil, fmt.Errorf("não foi possível ler %s: %w (baixe o JSON OAuth Desktop no Google Cloud Console)", credentialsPath, err)
	}
	config, err := google.ConfigFromJSON(data, gmail.GmailReadonlyScope)
	if err != nil {
		return nil, fmt.Errorf("credenciais OAuth inválidas em %s: %w", credentialsPath, err)
	}
	return config, nil
}

func runSync() {
	apiBaseURL := envOrDefault("ORQUESTRADOR_API_URL", "http://localhost:5190")
	integrationKey := strings.TrimSpace(os.Getenv("ORQUESTRADOR_INTEGRATION_KEY"))
	if integrationKey == "" {
		log.Fatal("ORQUESTRADOR_INTEGRATION_KEY deve ser configurada")
	}
	syncStatePath := envOrDefault("ORQUESTRADOR_SYNC_STATE_PATH", "cmd/scraper/sync_state.json")
	credentialsPath := envOrDefault("ORQUESTRADOR_GMAIL_CREDENTIALS_PATH", "cmd/scraper/credentials.json")
	tokenPath := envOrDefault("ORQUESTRADOR_GMAIL_TOKEN_PATH", "cmd/scraper/token.json")

	state, err := loadSyncState(syncStatePath)
	if err != nil {
		log.Fatalf("Não foi possível ler o estado de sincronização: %v", err)
	}
	config, err := loadOAuthConfig(credentialsPath)
	if err != nil {
		log.Fatal(err)
	}

	ctx := context.Background()
	client, err := getClient(ctx, config, tokenPath, true)
	if err != nil {
		log.Fatal(err)
	}
	srv, err := gmail.NewService(ctx, option.WithHTTPClient(client))
	if err != nil {
		log.Fatalf("Erro ao recuperar o cliente do Gmail: %v", err)
	}

	executedAt := time.Now().UTC()
	user := "me"
	query := buildGmailQuery(state)

	requestDelayMs := 300
	if raw := strings.TrimSpace(os.Getenv("ORQUESTRADOR_GMAIL_REQUEST_DELAY_MS")); raw != "" {
		if parsed, parseErr := strconv.Atoi(raw); parseErr == nil && parsed >= 0 {
			requestDelayMs = parsed
		}
	}
	requestDelay := time.Duration(requestDelayMs) * time.Millisecond

	fmt.Printf("Varrendo a caixa de entrada (%s)...\n", query)
	messages, err := listAllMessages(srv, user, query, requestDelay)
	if err != nil {
		postSyncStatus(apiBaseURL, integrationKey, syncReport{
			Sucesso: false, Mensagem: "Falha ao consultar o Gmail: " + truncateRunes(err.Error(), 400), Erros: 1, ExecutadoEm: executedAt,
		})
		log.Fatalf("Erro ao buscar mensagens: %v", err)
	}

	found := 0
	imported := 0
	errorsCount := 0
	var maxInternalDate int64 = state.LastProcessedInternalDate
	httpClient := &http.Client{Timeout: 15 * time.Second}
	apiURL := strings.TrimRight(apiBaseURL, "/") + "/api/importacao/email"

	for index, summary := range messages {
		if index > 0 && requestDelay > 0 {
			// Espaça as chamadas para respeitar a cota por minuto do Gmail API.
			time.Sleep(requestDelay)
		}
		var msg *gmail.Message
		err := withRetry(fmt.Sprintf("mensagem %s", summary.Id), func() error {
			var getErr error
			msg, getErr = srv.Users.Messages.Get(user, summary.Id).Do()
			return getErr
		})
		if err != nil {
			log.Printf("Aviso: não foi possível ler a mensagem %s: %v", summary.Id, err)
			errorsCount++
			if isRateLimitError(err) {
				log.Printf("Aviso: interrompendo esta execução por limite de cota; o cursor não será avançado e o próximo ciclo tentará novamente.")
				break
			}
			continue
		}
		internalDate := msg.InternalDate
		if internalDate <= state.LastProcessedInternalDate && state.LastProcessedInternalDate > 0 {
			continue
		}
		if internalDate > maxInternalDate {
			maxInternalDate = internalDate
		}

		assunto := headerValue(msg, "Subject")
		remetente := headerValue(msg, "From")
		bodyText := ExtractBodyText(msg.Payload)
		contentForClassification := msg.Snippet + " " + truncateRunes(bodyText, 4000)
		classificacao := ClassifyEmail(assunto, contentForClassification, remetente)
		codigo := ExtractTrackingCode(assunto + " " + msg.Snippet + " " + bodyText)

		if codigo == "" || (classificacao != EmailShipping && classificacao != EmailDelivery) {
			continue
		}

		found++
		fmt.Printf("\nPacote encontrado: %s | (Email ID: %s)\n", codigo, msg.Id)

		receivedAt := executedAt
		if internalDate > 0 {
			receivedAt = time.UnixMilli(internalDate).UTC()
		}
		payload := map[string]string{
			"externalId":     msg.Id,
			"remetente":      remetente,
			"assunto":        truncateRunes(assunto, 300),
			"recebidaEm":     receivedAt.Format(time.RFC3339),
			"codigoRastreio": codigo,
			"loja":           ParseStoreName(remetente),
			"descricao":      "Capturado automaticamente via e-mail",
			"tipo":           string(classificacao),
		}
		jsonValue, err := json.Marshal(payload)
		if err != nil {
			errorsCount++
			continue
		}

		reqHTTP, err := http.NewRequest("POST", apiURL, bytes.NewBuffer(jsonValue))
		if err != nil {
			fmt.Printf("   Erro ao montar a requisição HTTP: %v\n", err)
			errorsCount++
			continue
		}
		reqHTTP.Header.Set("Content-Type", "application/json")
		reqHTTP.Header.Set("X-Email-Ingestion-Key", integrationKey)

		fmt.Printf("   -> Enviando requisição para o Orquestrador...\n")
		resp, err := httpClient.Do(reqHTTP)
		if err != nil {
			fmt.Printf("   Falha ao conectar com a API: %v\n", err)
			errorsCount++
			continue
		}
		var apiResult struct {
			Imported bool   `json:"imported"`
			Reason   string `json:"reason"`
		}
		_ = json.NewDecoder(resp.Body).Decode(&apiResult)
		resp.Body.Close()
		switch {
		case resp.StatusCode == http.StatusUnauthorized:
			fmt.Println("   Acesso negado (401): a chave de integração foi rejeitada.")
			errorsCount++
		case resp.StatusCode >= 200 && resp.StatusCode < 300:
			if apiResult.Imported {
				imported++
				fmt.Printf("   Sucesso! API salvou o pacote. Status: %d\n", resp.StatusCode)
			} else {
				fmt.Printf("   Mensagem já importada anteriormente (%s).\n", apiResult.Reason)
			}
		default:
			fmt.Printf("   API rejeitou o pacote. Status: %d\n", resp.StatusCode)
			errorsCount++
		}
	}

	if found == 0 {
		fmt.Println("Nenhum e-mail de envio/entrega com código de rastreio foi encontrado.")
	}

	finishedAt := time.Now().UTC()
	if errorsCount == 0 {
		if maxInternalDate == 0 {
			maxInternalDate = finishedAt.UnixMilli()
		}
		if err := saveSyncState(syncStatePath, syncState{
			LastSuccessfulSync:        finishedAt,
			LastProcessedInternalDate: maxInternalDate,
		}); err != nil {
			log.Printf("Não foi possível salvar o estado de sincronização: %v", err)
		}
	}

	message := fmt.Sprintf("Sincronização concluída: %d mensagens candidatas, %d importadas, %d erros.", found, imported, errorsCount)
	if errorsCount > 0 {
		message = fmt.Sprintf("Sincronização com falhas: %d mensagens candidatas, %d importadas, %d erros.", found, imported, errorsCount)
	}
	fmt.Println(message)
	postSyncStatus(apiBaseURL, integrationKey, syncReport{
		Sucesso:              errorsCount == 0,
		Mensagem:             message,
		MensagensEncontradas: found,
		Importados:           imported,
		Erros:                errorsCount,
		ExecutadoEm:          finishedAt,
	})
	if errorsCount > 0 {
		os.Exit(1)
	}
}

func main() {
	credentialsPath := envOrDefault("ORQUESTRADOR_GMAIL_CREDENTIALS_PATH", "cmd/scraper/credentials.json")
	tokenPath := envOrDefault("ORQUESTRADOR_GMAIL_TOKEN_PATH", "cmd/scraper/token.json")

	command := "sync"
	if len(os.Args) > 1 {
		command = os.Args[1]
	}
	switch command {
	case "auth":
		if err := authenticate(credentialsPath, tokenPath); err != nil {
			log.Fatal(err)
		}
	case "sync":
		runSync()
	default:
		fmt.Fprintf(os.Stderr, "Uso: %s [sync|auth]\n", os.Args[0])
		os.Exit(2)
	}
}
