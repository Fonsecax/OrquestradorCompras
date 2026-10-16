package main

import "testing"

func TestExtractTrackingCode(t *testing.T) {
	if got := ExtractTrackingCode("Seu código é AB123456789BR."); got != "AB123456789BR" {
		t.Fatalf("got %q", got)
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
