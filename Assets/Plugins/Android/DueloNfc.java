package com.digimongateway.nfc;

import android.app.Activity;
import android.nfc.NfcAdapter;
import android.nfc.Tag;
import android.nfc.cardemulation.HostApduService;
import android.nfc.tech.IsoDep;
import android.os.Bundle;
import android.os.Handler;
import android.os.Looper;

import java.nio.charset.StandardCharsets;
import java.util.Arrays;
import java.util.Random;

/**
 * Duelo por NFC: encostar as costas de dois celulares com o jogo na tela "NFC Duel" troca o uid e o nome dos dois
 * Tamers; o resto (convite, aceite e a luta ao vivo) segue pelo Firestore, como o duelo entre amigos.
 *
 * Celular com celular não tem "Android Beam" (saiu no Android 10): um lado precisa ser o cartão (HCE, o serviço
 * abaixo) e o outro o leitor (reader mode). Como os dois rodam o mesmo código, cada um alterna sozinho entre ler e
 * ser lido, com tempos sorteados, até um pegar o outro. Quem LEU vira o anfitrião (manda o convite); quem foi lido
 * vira o convidado (aceita sozinho).
 *
 * Mensagens (APDU): SELECT do AID F0 44 49 47 49 44 55 45 ("DIGIDUE") e depois o comando 80 10 00 00 com "uid|nome"
 * de quem lê; a resposta traz o "uid|nome" de quem foi lido + 90 00.
 */
public class DueloNfc {
    static final byte[] AID = { (byte) 0xF0, 0x44, 0x49, 0x47, 0x49, 0x44, 0x55, 0x45 };
    static final byte[] OK = { (byte) 0x90, 0x00 };
    static final byte[] ERRO = { 0x6A, (byte) 0x82 };

    /** "uid|nome" deste Tamer (o que vai para o outro celular). null = desligado. */
    static volatile String meuDado;
    /** Resultado para o Unity: "host|uid|nome" (eu li) ou "convidado|uid|nome" (fui lido). */
    private static volatile String resultado;

    private static Handler handler;
    private static boolean lendo;
    private static final Random sorteio = new Random();

    /** O celular tem NFC e ele está ligado? (0 = sem NFC, 1 = desligado nas configurações, 2 = pronto) */
    public static int estado(Activity a) {
        NfcAdapter nfc = NfcAdapter.getDefaultAdapter(a);
        if (nfc == null) return 0;
        return nfc.isEnabled() ? 2 : 1;
    }

    /** Começa a procurar outro celular (alternando entre ler e ser lido). */
    public static void ligar(final Activity a, String dado) {
        meuDado = dado;
        resultado = null;
        a.runOnUiThread(new Runnable() {
            @Override public void run() {
                if (handler == null) handler = new Handler(Looper.getMainLooper());
                handler.removeCallbacksAndMessages(null);
                alternar(a);
            }
        });
    }

    /** Para de procurar (sai da tela). */
    public static void desligar(final Activity a) {
        meuDado = null;
        a.runOnUiThread(new Runnable() {
            @Override public void run() {
                if (handler != null) handler.removeCallbacksAndMessages(null);
                pararLeitura(a);
            }
        });
    }

    /** O que aconteceu (uma vez): "host|uid|nome", "convidado|uid|nome" ou null. */
    public static String pegar() {
        String r = resultado;
        resultado = null;
        return r;
    }

    // ------------------------------------------------------------ Alternância leitor / cartão

    private static void alternar(final Activity a) {
        if (meuDado == null || resultado != null) { pararLeitura(a); return; }
        if (lendo) pararLeitura(a); else comecarLeitura(a);
        // Tempos diferentes em cada celular: uma hora um está lendo enquanto o outro é cartão.
        int ms = lendo ? 350 + sorteio.nextInt(450) : 450 + sorteio.nextInt(650);
        handler.postDelayed(new Runnable() { @Override public void run() { alternar(a); } }, ms);
    }

    private static void comecarLeitura(final Activity a) {
        NfcAdapter nfc = NfcAdapter.getDefaultAdapter(a);
        if (nfc == null || !nfc.isEnabled()) return;
        Bundle extras = new Bundle();
        extras.putInt(NfcAdapter.EXTRA_READER_PRESENCE_CHECK_DELAY, 250);
        int flags = NfcAdapter.FLAG_READER_NFC_A | NfcAdapter.FLAG_READER_NFC_B | NfcAdapter.FLAG_READER_SKIP_NDEF_CHECK
                | NfcAdapter.FLAG_READER_NO_PLATFORM_SOUNDS;
        try {
            nfc.enableReaderMode(a, new NfcAdapter.ReaderCallback() {
                @Override public void onTagDiscovered(Tag tag) { ler(tag); }
            }, flags, extras);
            lendo = true;
        } catch (Exception e) { lendo = false; }
    }

    private static void pararLeitura(Activity a) {
        NfcAdapter nfc = NfcAdapter.getDefaultAdapter(a);
        try { if (nfc != null) nfc.disableReaderMode(a); } catch (Exception ignored) { }
        lendo = false;
    }

    /** Leitor: achou o outro celular. Manda o meu dado e recebe o dele. */
    private static void ler(Tag tag) {
        String meu = meuDado;
        if (meu == null) return;
        IsoDep iso = IsoDep.get(tag);
        if (iso == null) return;
        try {
            iso.connect();
            iso.setTimeout(2000);
            byte[] select = new byte[6 + AID.length];
            select[0] = 0x00; select[1] = (byte) 0xA4; select[2] = 0x04; select[3] = 0x00; select[4] = (byte) AID.length;
            System.arraycopy(AID, 0, select, 5, AID.length);
            select[select.length - 1] = 0x00;
            if (!termina(iso.transceive(select), OK)) return;
            byte[] dado = meu.getBytes(StandardCharsets.UTF_8);
            byte[] cmd = new byte[5 + dado.length + 1];
            cmd[0] = (byte) 0x80; cmd[1] = 0x10; cmd[2] = 0x00; cmd[3] = 0x00; cmd[4] = (byte) dado.length;
            System.arraycopy(dado, 0, cmd, 5, dado.length);
            cmd[cmd.length - 1] = 0x00;
            byte[] resp = iso.transceive(cmd);
            if (!termina(resp, OK) || resp.length <= 2) return;
            String dele = new String(Arrays.copyOf(resp, resp.length - 2), StandardCharsets.UTF_8);
            if (resultado == null) resultado = "host|" + dele;
        } catch (Exception ignored) {
        } finally {
            try { iso.close(); } catch (Exception ignored) { }
        }
    }

    private static boolean termina(byte[] r, byte[] fim) {
        if (r == null || r.length < fim.length) return false;
        for (int i = 0; i < fim.length; i++) if (r[r.length - fim.length + i] != fim[i]) return false;
        return true;
    }

    // ------------------------------------------------------------ Cartão (HCE)

    /** Fui lido: responde com o meu dado e guarda o do leitor. Declarado no AndroidManifest (DueloNfc.androidlib). */
    public static class Servico extends HostApduService {
        @Override public byte[] processCommandApdu(byte[] apdu, Bundle extras) {
            String meu = meuDado;
            if (meu == null || apdu == null || apdu.length < 4) return ERRO;
            // SELECT do nosso AID.
            if (apdu[0] == 0x00 && apdu[1] == (byte) 0xA4) {
                if (apdu.length < 5 + AID.length) return ERRO;
                byte[] aid = Arrays.copyOfRange(apdu, 5, 5 + AID.length);
                return Arrays.equals(aid, AID) ? OK : ERRO;
            }
            // Troca: o leitor manda o dele, eu devolvo o meu.
            if (apdu[0] == (byte) 0x80 && apdu[1] == 0x10 && apdu.length >= 5) {
                int n = apdu[4] & 0xFF;
                if (apdu.length < 5 + n) return ERRO;
                String dele = new String(apdu, 5, n, StandardCharsets.UTF_8);
                if (resultado == null) resultado = "convidado|" + dele;
                byte[] dado = meu.getBytes(StandardCharsets.UTF_8);
                byte[] resp = new byte[dado.length + 2];
                System.arraycopy(dado, 0, resp, 0, dado.length);
                resp[dado.length] = OK[0];
                resp[dado.length + 1] = OK[1];
                return resp;
            }
            return ERRO;
        }

        @Override public void onDeactivated(int reason) { }
    }
}
