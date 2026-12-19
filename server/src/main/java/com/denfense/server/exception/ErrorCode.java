package com.denfense.server.exception;

import org.springframework.http.HttpStatus;

public enum ErrorCode {

    GAME_SESSION_NOT_FOUND(HttpStatus.NOT_FOUND, "게임 세션을 찾을 수 없습니다."),
    GAME_ALREADY_OVER(HttpStatus.CONFLICT, "이미 종료된 게임 세션입니다."),
    INSUFFICIENT_GOLD(HttpStatus.CONFLICT, "골드가 부족합니다."),
    BOARD_FULL(HttpStatus.CONFLICT, "보드판이 가득 찼습니다."),
    BOARD_OBJECT_NOT_FOUND(HttpStatus.NOT_FOUND, "해당 보드 객체를 찾을 수 없습니다."),
    INVALID_BOARD_POSITION(HttpStatus.BAD_REQUEST, "유효하지 않은 보드 좌표입니다."),
    BOARD_STATE_INCONSISTENT(HttpStatus.CONFLICT, "보드 상태 불일치 에러가 발생했습니다."),
    INVALID_MERGE(HttpStatus.BAD_REQUEST, "잘못된 합성 시도입니다."),
    INVALID_INJECTOR(HttpStatus.BAD_REQUEST, "잘못된 인젝터 주입 시도입니다."),
    INVALID_REQUEST(HttpStatus.BAD_REQUEST, "잘못된 요청 형식입니다."),
    SHOP_QUOTE_CHANGED(HttpStatus.CONFLICT, "상품 정보가 변경되었습니다. 다시 확인해 주세요."),
    SHOP_LIMIT_REACHED(HttpStatus.CONFLICT, "상품 구매 또는 새로고침 한도에 도달했습니다."),
    SHOP_AD_UNAVAILABLE(HttpStatus.SERVICE_UNAVAILABLE, "현재 광고를 이용할 수 없습니다."),
    SHOP_AD_INVALID(HttpStatus.CONFLICT, "광고 완료 정보를 확인할 수 없습니다."),
    SHOP_BALANCE_CAP(HttpStatus.CONFLICT, "보유 수량 한도로 상품을 구매할 수 없습니다."),
    SHOP_LEGACY_DISABLED(HttpStatus.CONFLICT, "상점을 새로 열고 구매해 주세요."),
    USER_NOT_FOUND(HttpStatus.NOT_FOUND, "사용자 정보를 찾을 수 없습니다."),
    SHOP_PRODUCT_NOT_FOUND(HttpStatus.NOT_FOUND, "가챠 상품을 찾을 수 없습니다."),
    SHOP_PRODUCT_INACTIVE(HttpStatus.UNPROCESSABLE_ENTITY, "비활성화된 가챠 상품입니다."),
    GACHA_POOL_NOT_FOUND(HttpStatus.NOT_FOUND, "가챠 풀을 찾을 수 없습니다."),
    GACHA_POOL_INACTIVE(HttpStatus.UNPROCESSABLE_ENTITY, "비활성화된 가챠 풀입니다."),
    UNSUPPORTED_CURRENCY(HttpStatus.UNPROCESSABLE_ENTITY, "지원하지 않는 가챠 구매 재화입니다."),
    INSUFFICIENT_DIAMOND(HttpStatus.CONFLICT, "다이아가 부족합니다."),
    PURCHASE_REQUEST_CONFLICT(HttpStatus.CONFLICT, "동일한 구매 요청 ID를 다른 상품에 사용할 수 없습니다."),
    PURCHASE_ALREADY_PROCESSING(HttpStatus.CONFLICT, "이미 처리 중인 구매 요청입니다."),
    ALIEN_SPEC_NOT_FOUND(HttpStatus.NOT_FOUND, "추첨된 Alien 정보를 찾을 수 없습니다."),
    PURCHASE_RESPONSE_RESTORE_FAILED(HttpStatus.INTERNAL_SERVER_ERROR, "저장된 가챠 구매 응답을 복원하지 못했습니다."),
    USER_ALIEN_NOT_FOUND(HttpStatus.NOT_FOUND, "보유하지 않은 왹져입니다."),
    MAX_ALIEN_LEVEL_REACHED(HttpStatus.CONFLICT, "왹져가 최대 레벨에 도달했습니다."),
    INSUFFICIENT_ALIEN_PIECES(HttpStatus.CONFLICT, "왹져 전용 조각 및 왹져 DNA가 부족합니다."),
    INSUFFICIENT_ACCOUNT_GOLD(HttpStatus.CONFLICT, "계정 골드가 부족합니다."),
    INSUFFICIENT_GROWTH_CELL(HttpStatus.CONFLICT, "성장 세포가 부족합니다."),
    INVALID_UPGRADE_REQUEST(HttpStatus.BAD_REQUEST, "잘못된 강화 요청입니다."),
    INSUFFICIENT_HEART(HttpStatus.CONFLICT, "하트가 부족합니다."),
    GAME_SESSION_CREATE_FAILED(HttpStatus.INTERNAL_SERVER_ERROR, "게임 세션 생성에 실패했습니다."),
    INVALID_GAME_ENTRY_REQUEST(HttpStatus.BAD_REQUEST, "잘못된 게임 입장 요청입니다."),
    GAME_SESSION_OWNERSHIP_MISMATCH(HttpStatus.FORBIDDEN, "세션 소유권이 일치하지 않습니다."),
    GAME_NOT_FINISHED(HttpStatus.BAD_REQUEST, "아직 게임이 종료되지 않았습니다."),
    INVALID_GAME_FINISH_REQUEST(HttpStatus.BAD_REQUEST, "잘못된 게임 종료 요청입니다."),
    GAME_REWARD_CALCULATION_FAILED(HttpStatus.INTERNAL_SERVER_ERROR, "보상 계산에 실패했습니다."),
    MYTHIC_BREEDING_SLOT_NOT_FOUND(HttpStatus.NOT_FOUND, "교배 슬롯을 찾을 수 없습니다."),
    MYTHIC_BREEDING_SLOT_LOCKED(HttpStatus.CONFLICT, "교배 슬롯이 잠겨 있습니다."),
    MYTHIC_BREEDING_SLOT_BUSY(HttpStatus.CONFLICT, "교배 슬롯을 사용할 수 없습니다."),
    MYTHIC_BREEDING_INVALID_PARENT(HttpStatus.BAD_REQUEST, "교배 부모가 유효하지 않습니다."),
    MYTHIC_BREEDING_NOT_READY(HttpStatus.CONFLICT, "교배 보상이 아직 준비되지 않았습니다."),
    MYTHIC_BREEDING_BALANCE_CAP(HttpStatus.CONFLICT, "보유 조각 한도로 교배 보상을 받을 수 없습니다. 조각 사용 후 다시 시도해 주세요."),
    MYTHIC_BREEDING_REQUEST_CONFLICT(HttpStatus.CONFLICT, "교배 요청이 충돌했습니다."),
    MYTHIC_BREEDING_RESULT_NOT_FOUND(HttpStatus.INTERNAL_SERVER_ERROR, "교배 결과를 찾을 수 없습니다."),
    MYTHIC_BREEDING_ACCELERATION_INVALID(HttpStatus.BAD_REQUEST, "교배 가속 요청이 유효하지 않습니다."),
    BATTLE_ROSTER_REGISTRATION_FORBIDDEN(HttpStatus.FORBIDDEN, "개발용 Battle 참가자 등록은 로컬 환경에서만 허용됩니다."),
    BATTLE_ROSTER_REGISTRATION_INVALID(HttpStatus.BAD_REQUEST, "Battle 참가자 등록 정보가 유효하지 않습니다."),
    PLANET_NOT_FOUND(HttpStatus.NOT_FOUND, "행성 정보를 찾을 수 없습니다."),
    PLANET_LOCKED(HttpStatus.FORBIDDEN, "해금되지 않은 행성입니다."),
    BATTLE_ENTRY_CONFLICT(HttpStatus.CONFLICT, "Battle 입장 예약 정보가 충돌했습니다."),
    BATTLE_ENTRY_REFUNDED(HttpStatus.CONFLICT, "이미 반환 처리된 Battle 입장입니다."),
    BATTLE_ENTRY_REFUND_INVALID(HttpStatus.CONFLICT, "반환할 수 없는 Battle 입장입니다."),
    DAILY_CONTENT_NOT_FOUND(HttpStatus.NOT_FOUND, "일일 콘텐츠 또는 Stage를 찾을 수 없습니다."),
    DAILY_CONTENT_STAGE_LOCKED(HttpStatus.FORBIDDEN, "아직 해금되지 않은 일일 콘텐츠 Stage입니다."),
    DAILY_CONTENT_ENTRY_EXHAUSTED(HttpStatus.CONFLICT, "오늘의 일일 콘텐츠 입장 횟수를 모두 사용했습니다."),
    DAILY_CONTENT_REQUEST_CONFLICT(HttpStatus.CONFLICT, "일일 콘텐츠 요청 정보가 충돌했습니다."),
    DAILY_CONTENT_RUN_NOT_FOUND(HttpStatus.NOT_FOUND, "일일 콘텐츠 실행 정보를 찾을 수 없습니다."),
    DAILY_CONTENT_RESULT_INVALID(HttpStatus.CONFLICT, "처리할 수 없는 일일 콘텐츠 결과입니다."),
    DAILY_CONTENT_RESULT_FORBIDDEN(HttpStatus.FORBIDDEN, "신뢰되지 않은 일일 콘텐츠 결과 요청입니다."),
    DAILY_CONTENT_SWEEP_LOCKED(HttpStatus.FORBIDDEN, "클리어하지 않은 Stage는 소탕할 수 없습니다."),
    QUEST_NOT_FOUND(HttpStatus.NOT_FOUND, "퀘스트 또는 누적 보상을 찾을 수 없습니다."),
    QUEST_NOT_COMPLETED(HttpStatus.CONFLICT, "아직 완료하지 않은 퀘스트입니다."),
    QUEST_MILESTONE_LOCKED(HttpStatus.CONFLICT, "활동도가 부족해 누적 보상을 받을 수 없습니다."),
    QUEST_BALANCE_CAP(HttpStatus.CONFLICT, "재화 보유 한도를 초과합니다. 재화를 사용한 뒤 다시 받아 주세요."),
    QUEST_REQUEST_CONFLICT(HttpStatus.CONFLICT, "동일한 퀘스트 보상 요청 ID가 충돌했습니다."),
    ACHIEVEMENT_NOT_FOUND(HttpStatus.NOT_FOUND, "업적을 찾을 수 없습니다."),
    ACHIEVEMENT_NOT_COMPLETED(HttpStatus.CONFLICT, "아직 완료하지 않은 업적입니다."),
    BATTLE_SETTLEMENT_CONFLICT(HttpStatus.CONFLICT,"Battle settlement conflict"), BATTLE_SUMMARY_INVALID(HttpStatus.BAD_REQUEST,"Invalid battle summary"), BATTLE_PARTICIPANT_MISMATCH(HttpStatus.BAD_REQUEST,"Invalid participants"), BATTLE_BALANCE_VERSION_MISMATCH(HttpStatus.CONFLICT,"Balance version mismatch"), BATTLE_CONTENT_HASH_MISMATCH(HttpStatus.CONFLICT,"Balance content hash mismatch"), BATTLE_UNKNOWN_MONSTER(HttpStatus.BAD_REQUEST,"Unknown monster"), BATTLE_REQUEST_CONFLICT(HttpStatus.CONFLICT,"Battle request conflict"),
    RESOURCE_NOT_FOUND(HttpStatus.NOT_FOUND, "요청한 경로를 찾을 수 없습니다."),
    INTERNAL_SERVER_ERROR(HttpStatus.INTERNAL_SERVER_ERROR, "예상치 못한 서버 에러가 발생했습니다.");

    private final HttpStatus status;
    private final String message;

    ErrorCode(HttpStatus status, String message) {
        this.status = status;
        this.message = message;
    }

    public HttpStatus getStatus() {
        return status;
    }

    public String getMessage() {
        return message;
    }
}
