-- Ejerce: contadores integer range 0 to 9 / 0 to 5 (reloj mm:ss) con comparaciones de fin de cuenta y conversion to_unsigned de anchos distintos.
library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;

entity iw_clock_mmss is
  port (
    clk     : in  std_logic;
    rst     : in  std_logic;
    tick_1s : in  std_logic;
    sec_u   : out std_logic_vector(3 downto 0);
    sec_t   : out std_logic_vector(2 downto 0);
    min_u   : out std_logic_vector(3 downto 0);
    min_t   : out std_logic_vector(2 downto 0)
  );
end entity iw_clock_mmss;

architecture rtl of iw_clock_mmss is
  signal s_u : integer range 0 to 9 := 0;
  signal s_t : integer range 0 to 5 := 0;
  signal m_u : integer range 0 to 9 := 0;
  signal m_t : integer range 0 to 5 := 0;
begin
  process (clk)
  begin
    if rising_edge(clk) then
      if rst = '1' then
        s_u <= 0;
        s_t <= 0;
        m_u <= 0;
        m_t <= 0;
      elsif tick_1s = '1' then
        if s_u = 9 then
          s_u <= 0;
          if s_t = 5 then
            s_t <= 0;
            if m_u = 9 then
              m_u <= 0;
              if m_t = 5 then
                m_t <= 0;
              else
                m_t <= m_t + 1;
              end if;
            else
              m_u <= m_u + 1;
            end if;
          else
            s_t <= s_t + 1;
          end if;
        else
          s_u <= s_u + 1;
        end if;
      end if;
    end if;
  end process;

  sec_u <= std_logic_vector(to_unsigned(s_u, 4));
  sec_t <= std_logic_vector(to_unsigned(s_t, 3));
  min_u <= std_logic_vector(to_unsigned(m_u, 4));
  min_t <= std_logic_vector(to_unsigned(m_t, 3));
end architecture rtl;
