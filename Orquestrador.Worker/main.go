package main

import (
	"database/sql"
	"encoding/json"
	"fmt"
	"log"
	"os"
	"strings"
	"time"

	"github.com/joho/godotenv"
	_ "github.com/lib/pq"
)

func main() {
	// 1. Carrega as variÃƒÂ¡veis de ambiente do arquivo .env
	err := godotenv.Load()
	if err != nil {
		log.Println("Aviso: Arquivo .env nÃƒÂ£o encontrado. Usando variÃƒÂ¡veis de ambiente do SO.")
	}

	// 2. Resgata os valores de forma segura (tudo vem como string)
	host := os.Getenv("DB_HOST")
	port := os.Getenv("DB_PORT")
	user := os.Getenv("DB_USER")
	password := os.Getenv("DB_PASSWORD")
	dbname := os.Getenv("DB_NAME")

	// 3. Monta a string de conexÃƒÂ£o (note que port agora usa %s pois ÃƒÂ© uma string)
	psqlInfo := fmt.Sprintf("host=%s port=%s user=%s password=%s dbname=%s sslmode=disable",
		host, port, user, password, dbname)

	db, err := sql.Open("postgres", psqlInfo)
	if err != nil {
		log.Fatalf("Erro ao abrir conexÃƒÂ£o: %v\n", err)
	}
	defer db.Close()

	err = db.Ping()
	if err != nil {
		log.Fatalf("Erro ao pingar o banco de dados: %v\n", err)
	}

	fmt.Println("Worker conectado ao PostgreSql com sucesso.")
	fmt.Println("Iniciando a esteira de rastreio!")

	ticker := time.NewTicker(10 * time.Second)
	defer ticker.Stop()

	for t := range ticker.C {
		fmt.Printf("[%s] Buscando pacotes pendentes de atualizaÃƒÂ§ÃƒÂ£o...\n", t.Format("15:04:05"))
		processarPacotes(db)
	}
}

type Pacote struct {
	Id             string
	CodigoRastreio string
	StatusAtual    string
}

type Evento struct {
	Data   string `json:"data"`
	Status string `json:"status"`
	Local  string `json:"local"`
}

func processarPacotes(db *sql.DB) {
	query := `
		SELECT "Id", "CodigoRastreio", "StatusAtual" 
		FROM "Pacotes" 
		WHERE "StatusAtual" != 'Entregue'
	`

	rows, err := db.Query(query)
	if err != nil {
		log.Printf("Erro ao buscar pacotes: %v\n", err)
		return
	}
	defer rows.Close()

	var pacotesPendentes []Pacote

	// Itera sobre as linhas retornadas pelo banco
	for rows.Next() {
		var p Pacote
		if err := rows.Scan(&p.Id, &p.CodigoRastreio, &p.StatusAtual); err != nil {
			log.Printf("Erro ao ler linha: %v\n", err)
			continue
		}
		pacotesPendentes = append(pacotesPendentes, p)
	}

	// Verifica se a iteraÃƒÂ§ÃƒÂ£o teve algum erro invisÃƒÂ­vel
	if err := rows.Err(); err != nil {
		log.Printf("Erro na iteraÃƒÂ§ÃƒÂ£o das linhas: %v\n", err)
		return
	}

	// Imprime o resultado
	if len(pacotesPendentes) == 0 {
		fmt.Println("   -> Nenhum pacote pendente no momento.")
		fmt.Println(strings.Repeat("-", 40))
		return
	}

	fmt.Printf("   -> Atualizando %d pacote(s)...\n", len(pacotesPendentes))

	for _, p := range pacotesPendentes {
		// 1. Descobre o novo status
		novoStatus, local := simularProximoPasso(p.StatusAtual)

		// 2. Cria o evento e converte para JSON
		novoEvento := Evento{
			Data:   time.Now().Format(time.RFC3339), // Formato ISO 8601
			Status: novoStatus,
			Local:  local,
		}

		// Note que transformamos em um array (slice) de 1 item para facilitar a concatenaÃƒÂ§ÃƒÂ£o no SQL
		eventoJSON, _ := json.Marshal([]Evento{novoEvento})

		// 3. O UPDATE blindado e performÃƒÂ¡tico
		updateQuery := `
			UPDATE "Pacotes"
			SET "StatusAtual" = $1,
			    "HistoricoBruto" = COALESCE("HistoricoBruto"::jsonb, '[]'::jsonb) || $2::jsonb
			WHERE "Id" = $3
		`

		_, err := db.Exec(updateQuery, novoStatus, string(eventoJSON), p.Id)
		if err != nil {
			log.Printf("      Ã¢ÂÅ’ Erro ao atualizar %s: %v\n", p.CodigoRastreio, err)
		} else {
			fmt.Printf("      Ã¢Å“â€¦ Pacote %s avanÃƒÂ§ou para: [%s]\n", p.CodigoRastreio, novoStatus)
		}
	}
	fmt.Println(strings.Repeat("-", 40))
}

func simularProximoPasso(statusAtual string) (string, string) {
	switch statusAtual {
	case "Aguardando Postagem":
		return "Objeto Postado", "AgÃƒÂªncia dos Correios - RJ"
	case "Objeto Postado":
		return "Em TrÃƒÂ¢nsito", "Centro de Tratamento - SP"
	case "Em TrÃƒÂ¢nsito":
		return "Saiu para Entrega", "Unidade de DistribuiÃƒÂ§ÃƒÂ£o Local"
	case "Saiu para Entrega":
		return "Entregue", "EndereÃƒÂ§o do DestinatÃƒÂ¡rio"
	default:
		return "Em TrÃƒÂ¢nsito", "Sistema de Roteamento"
	}
}
