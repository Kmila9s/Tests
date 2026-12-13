-- v3.2.7 L4 (own design, MIT): the detector of fsm_onehot with a synchronous reset and an initial value: GHDL hands yosys
-- an init attribute, and fsm_detect leaves a register that has one as declared.
entity fsm_init is port (clk, rst, x : in bit; hit : out bit); end;
architecture rtl of fsm_init is
  type state_t is (IDLE, GOT1, GOT11, GOT110, FOUND);
  signal state : state_t := IDLE;
begin
  process (clk) begin
    if clk'event and clk = '1' then
      if rst = '1' then
        state <= IDLE;
      else
        case state is
          when IDLE   => if x = '1' then state <= GOT1; end if;
          when GOT1   => if x = '1' then state <= GOT11; else state <= IDLE; end if;
          when GOT11  => if x = '0' then state <= GOT110; end if;
          when GOT110 => if x = '1' then state <= FOUND; else state <= IDLE; end if;
          when others => null;
        end case;
      end if;
    end if;
  end process;
  hit <= '1' when state = FOUND else '0';
end;
