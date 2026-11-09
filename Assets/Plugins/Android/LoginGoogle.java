package com.digimongateway.login;

import android.app.Activity;
import android.os.CancellationSignal;

import androidx.credentials.ClearCredentialStateRequest;
import androidx.credentials.Credential;
import androidx.credentials.CredentialManager;
import androidx.credentials.CredentialManagerCallback;
import androidx.credentials.CustomCredential;
import androidx.credentials.GetCredentialRequest;
import androidx.credentials.GetCredentialResponse;
import androidx.credentials.exceptions.ClearCredentialException;
import androidx.credentials.exceptions.GetCredentialCancellationException;
import androidx.credentials.exceptions.GetCredentialException;

import com.google.android.libraries.identity.googleid.GetSignInWithGoogleOption;
import com.google.android.libraries.identity.googleid.GoogleIdTokenCredential;
import com.unity3d.player.UnityPlayer;

import java.util.concurrent.Executor;
import java.util.concurrent.Executors;

/**
 * Login com conta Google (Credential Manager do Android). Abre a janela de escolha de conta e devolve o
 * "ID token" para o Unity (ContaJogador.AoEntrarGoogle), que entra no Firebase Authentication com ele.
 * Erros vão para ContaJogador.AoFalharGoogle ("cancelado" quando o jogador fecha a janela).
 */
public class LoginGoogle {
    private static final Executor executor = Executors.newSingleThreadExecutor();

    /** ID do cliente web do projeto Firebase (o google-services.json vira o recurso default_web_client_id). */
    public static String clienteWeb(Activity a) {
        int id = a.getResources().getIdentifier("default_web_client_id", "string", a.getPackageName());
        return id == 0 ? "" : a.getString(id);
    }

    public static void entrar(final Activity a, final String objeto, String clienteWebInformado) {
        final String cliente = (clienteWebInformado == null || clienteWebInformado.isEmpty()) ? clienteWeb(a) : clienteWebInformado;
        if (cliente.isEmpty()) {
            UnityPlayer.UnitySendMessage(objeto, "AoFalharGoogle", "sem_cliente_web");
            return;
        }
        GetSignInWithGoogleOption opcao = new GetSignInWithGoogleOption.Builder(cliente).build();
        GetCredentialRequest pedido = new GetCredentialRequest.Builder().addCredentialOption(opcao).build();
        CredentialManager.create(a).getCredentialAsync(a, pedido, new CancellationSignal(), executor,
            new CredentialManagerCallback<GetCredentialResponse, GetCredentialException>() {
                @Override
                public void onResult(GetCredentialResponse resposta) {
                    Credential c = resposta.getCredential();
                    if (c instanceof CustomCredential
                        && GoogleIdTokenCredential.TYPE_GOOGLE_ID_TOKEN_CREDENTIAL.equals(c.getType())) {
                        try {
                            GoogleIdTokenCredential g = GoogleIdTokenCredential.Companion.createFrom(c.getData());
                            UnityPlayer.UnitySendMessage(objeto, "AoEntrarGoogle", g.getIdToken());
                        } catch (Exception e) {
                            UnityPlayer.UnitySendMessage(objeto, "AoFalharGoogle", "token: " + e.getMessage());
                        }
                    } else {
                        UnityPlayer.UnitySendMessage(objeto, "AoFalharGoogle", "credencial_inesperada");
                    }
                }

                @Override
                public void onError(GetCredentialException e) {
                    String msg = (e instanceof GetCredentialCancellationException)
                        ? "cancelado"
                        : e.getClass().getSimpleName() + ": " + e.getMessage();
                    UnityPlayer.UnitySendMessage(objeto, "AoFalharGoogle", msg);
                }
            });
    }

    /** Esquece a conta escolhida (na próxima vez a janela pergunta de novo). */
    public static void sair(Activity a) {
        CredentialManager.create(a).clearCredentialStateAsync(new ClearCredentialStateRequest(), new CancellationSignal(), executor,
            new CredentialManagerCallback<Void, ClearCredentialException>() {
                @Override public void onResult(Void v) { }
                @Override public void onError(ClearCredentialException e) { }
            });
    }
}
