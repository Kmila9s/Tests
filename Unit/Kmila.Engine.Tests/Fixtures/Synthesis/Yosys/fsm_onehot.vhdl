-- v3.2.7 L4 (own design, MIT): a Moore detector of "1101" whose case leaves unnamed states holding (`when others => null`):
-- yosys's fsm_detect takes it as a state register and fsm_recode makes it one-hot.
entity fsm_onehot is port (clk, rst, x : in bit; hit : out bit); end;
architecture rtl of fsm_onehot is
  type state_t is (IDLE, GOT1, GOT11, GOT110, FOUND);
  signal state : state_t;
begin
  process (clk, rst) begin
    if rst = '1' then
      state <= IDLE;
    elsif clk'event and clk = '1' then
      case state is
        when IDLE   => if x = '1' then state <= GOT1; end if;
        when GOT1   => if x = '1' then state <= GOT11; else state <= IDLE; end if;
        when GOT11  => if x = '0' then state <= GOT110; end if;
        when GOT110 => if x = '1' then state <= FOUND; else state <= IDLE; end if;
        when others => null;
      end case;
    end if;
  end process;
  hit <= '1' when state = FOUND else '0';
end;
