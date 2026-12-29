package main

import (
	"encoding/base64"
	"strings"
	"testing"
	"time"

	"google.golang.org/api/gmail/v1"
)

func TestExtractTrackingCode(t *testing.T) {
	if got := ExtractTrackingCode("Seu código é AB123456789BR."); got != "AB123456789BR" {
		t.Fatalf("got %q", got)
	}
	if got := ExtractTrackingCode("sem código aqui"); got != "" {
		t.Fatalf("got %q, want empty", got)
	}
}

func TestClassifyEmail(t *testing.T) {
	cases := []struct {
		subject, snippet string
		want             EmailClassification
	}{
		{"Seu pedido foi enviado", "Acompanhe o rastreio", EmailShipping},
		{"Pedido entregue", "Entrega realizada hoje", EmailDelivery},
		{"Pagamento aprovado", "Obrigado", EmailPayment},
		{"Mensagem", "Olá", EmailUnknown},
	}
	for _, test := range cases {
		if got := ClassifyEmail(test.subject, test.snippet, "loja@example.com"); got != test.want {
			t.Errorf("%q: got %q want %q", test.subject, got, test.want)
		}
	}
}

func TestParseStoreName(t *testing.T) {
	cases := map[string]string{
		"Mercado Livre <noreply@mercadolivre.com.br>": "Mercado Livre",
		"noreply@amazon.com.br":                       "noreply",
		"\"Loja & Cia\" <pedidos@loja.com>":           "Loja & Cia",
		"":                                            "Não identificada",
	}
	for sender, want := range cases {
		if got := ParseStoreName(sender); got != want {
			t.Errorf("ParseStoreName(%q) = %q, want %q", sender, got, want)
		}
	}
	if got := ParseStoreName(strings.Repeat("a", 200) + " <x@y.com>"); len([]rune(got)) > 120 {
		t.Fatalf("nome deveria ser truncado em 120 caracteres, got %d", len([]rune(got)))
	}
}

func TestExtractBodyTextDecodesAndStripsHTML(t *testing.T) {
	body := base64.RawURLEncoding.EncodeToString([]byte("<p>Seu pedido foi enviado. Rastreio: <b>AB123456789BR</b></p>"))
	payload := &gmail.MessagePart{
		MimeType: "multipart/alternative",
		Parts: []*gmail.MessagePart{
			{MimeType: "text/html", Body: &gmail.MessagePartBody{Data: body}},
		},
	}

	got := ExtractBodyText(payload)

	if !strings.Contains(got, "AB123456789BR") {
		t.Fatalf("texto extraído não contém código de rastreio: %q", got)
	}
	if strings.Contains(got, "<p>") || strings.Contains(got, "<b>") {
		t.Fatalf("html deveria ter sido removido: %q", got)
	}
}

func TestBuildGmailQueryUsesOverlappingWindow(t *testing.T) {
	empty := buildGmailQuery(syncState{})
	if !strings.Contains(empty, "newer_than:30d") {
		t.Fatalf("query inicial = %q", empty)
	}
	state := syncState{LastSuccessfulSync: time.Date(2026, 12, 28, 12, 0, 0, 0, time.UTC)}
	query := buildGmailQuery(state)
	if !strings.Contains(query, "after:2026/12/27") {
		t.Fatalf("query incremental = %q", query)
	}
}
